#import <AVFoundation/AVFoundation.h>
#import <mach/mach_time.h>
#include <stdatomic.h>

#define FA_QUEUE 2048
#define FA_VOICES 128
#define FA_RATE 44100.0

typedef struct { const float *data; unsigned length; double start; float volume; unsigned generation; bool rendered; bool loop; unsigned loopGeneration; float loopGain; unsigned loopPosition; } FAHit;
typedef struct {
    FAHit queue[FA_QUEUE], voices[FA_VOICES];
    _Atomic unsigned read, write, generation, active;
    _Atomic unsigned loopGeneration;
    _Atomic bool loopPaused;
    _Atomic double lastStart, lastDuration, lastRenderedStart;
    _Atomic float volume;
    double secondsPerTick;
    bool muted;
} FAMix;

// The audio callback performs bounded PCM mixing only: no allocation, I/O, locks or Objective-C calls.
static void render(FAMix *mix, double time, unsigned frames, float *out) {
    memset(out, 0, frames * sizeof(float));
    unsigned generation = atomic_load(&mix->generation);
    unsigned read = atomic_load(&mix->read), write = atomic_load(&mix->write);
    while (read != write) {
        FAHit hit = mix->queue[read]; read = (read + 1) % FA_QUEUE;
        if (hit.generation != generation) continue;
        // An audition has no map deadline. Start at the next available render
        // frame instead of discarding its attack to catch up to a past host time.
        if (isnan(hit.start)) { hit.start = time; atomic_store(&mix->lastStart, time); }
        unsigned slot = 0;
        for (unsigned i = 0; i < FA_VOICES; i++) {
            FAHit v = mix->voices[i];
            if (!v.data || v.generation != generation || (!v.loop && v.start + v.length / FA_RATE <= time)) { slot = i; break; }
            if (v.start < mix->voices[slot].start) slot = i;
        }
        mix->voices[slot] = hit;
    }
    atomic_store(&mix->read, read);
    unsigned active = 0;
    for (unsigned v = 0; v < FA_VOICES; v++) {
        FAHit hit = mix->voices[v];
        if (!hit.data || hit.generation != generation) continue;
        if (hit.loop) {
            // Loop position follows rendered samples so a paused loop never catches up to host time.
            if (atomic_load(&mix->loopPaused)) continue;
            bool stopping = hit.loopGeneration != atomic_load(&mix->loopGeneration);
            for (unsigned f = 0; f < frames; f++) {
                float target = stopping ? 0 : 1;
                hit.loopGain += fmaxf(-1.0f / 8820, fminf(1.0f / 8820, target - hit.loopGain));
                out[f] += hit.data[hit.loopPosition] * hit.volume * hit.loopGain;
                if (++hit.loopPosition == hit.length) hit.loopPosition = 0;
            }
            mix->voices[v].loopPosition = hit.loopPosition;
            mix->voices[v].loopGain = hit.loopGain;
            if (stopping && hit.loopGain == 0) mix->voices[v].data = NULL;
            else active++;
            continue;
        }
        long offset = llround((time - hit.start) * FA_RATE);
        if (offset >= hit.length) { mix->voices[v].data = NULL; continue; }
        active++;
        unsigned first = offset < 0 ? (unsigned)MIN((long)frames, -offset) : 0;
        unsigned end = (unsigned)MIN((long)frames, (long)hit.length - offset);
        if (!hit.rendered && first < end) {
            atomic_store(&mix->lastRenderedStart, time + first / FA_RATE);
            mix->voices[v].rendered = true;
        }
        for (unsigned f = first; f < end; f++) out[f] += hit.data[offset + f] * hit.volume;
    }
    atomic_store(&mix->active, active);
    float volume = atomic_load(&mix->volume);
    for (unsigned f = 0; f < frames; f++) out[f] = mix->muted ? 0 : fmaxf(-1, fminf(1, out[f] * volume));
}

@interface FAHitEngine : NSObject {
@public FAMix *mix;
}
@property AVAudioEngine *engine;
@property AVAudioSourceNode *source;
@end
@implementation FAHitEngine
- (void)dealloc { [_engine stop]; free(mix); }
@end

void *fa_hitsounds_open(int muted) {
    @autoreleasepool {
        FAHitEngine *owner = [FAHitEngine new]; owner->mix = calloc(1, sizeof(FAMix));
        FAMix *mix = owner->mix; mix->muted = muted > 0;
        atomic_store(&mix->volume, 1);
        mach_timebase_info_data_t base; mach_timebase_info(&base);
        mix->secondsPerTick = (double)base.numer / base.denom / 1e9;
        if (muted < 0) return (__bridge_retained void *)owner; // Offline PCM regression.
        owner.engine = [AVAudioEngine new];
        AVAudioFormat *format = [[AVAudioFormat alloc] initStandardFormatWithSampleRate:FA_RATE channels:1];
        owner.source = [[AVAudioSourceNode alloc] initWithFormat:format renderBlock:^OSStatus(BOOL *silent, const AudioTimeStamp *stamp, AVAudioFrameCount frames, AudioBufferList *output) {
            double time = stamp->mHostTime * mix->secondsPerTick;
            render(mix, time, frames, output->mBuffers[0].mData);
            *silent = mix->muted || atomic_load(&mix->active) == 0;
            return noErr;
        }];
        [owner.engine attachNode:owner.source];
        [owner.engine connect:owner.source to:owner.engine.mainMixerNode format:format];
        [owner.engine prepare];
        if (![owner.engine startAndReturnError:nil]) return NULL;
        return (__bridge_retained void *)owner;
    }
}
void fa_hitsounds_close(void *handle) {
    @autoreleasepool { FAHitEngine *owner = (__bridge_transfer FAHitEngine *)handle; [owner.engine stop]; }
}

void *fa_hitsounds_sample(const char *path) {
    @autoreleasepool {
        AVAudioFile *file = [[AVAudioFile alloc] initForReading:[NSURL fileURLWithPath:[NSString stringWithUTF8String:path]] error:nil];
        if (!file || file.length <= 0 || file.length * file.processingFormat.channelCount * 4 > 16 * 1024 * 1024) return NULL;
        AVAudioPCMBuffer *input = [[AVAudioPCMBuffer alloc] initWithPCMFormat:file.processingFormat frameCapacity:(AVAudioFrameCount)file.length];
        if (![file readIntoBuffer:input error:nil]) return NULL;
        AVAudioFormat *format = [[AVAudioFormat alloc] initStandardFormatWithSampleRate:FA_RATE channels:1];
        double frames = ceil(input.frameLength * FA_RATE / input.format.sampleRate) + 64;
        if (frames * 4 > 16 * 1024 * 1024) return NULL;
        AVAudioPCMBuffer *output = [[AVAudioPCMBuffer alloc] initWithPCMFormat:format frameCapacity:(AVAudioFrameCount)frames];
        AVAudioConverter *converter = [[AVAudioConverter alloc] initFromFormat:input.format toFormat:format];
        __block BOOL supplied = NO; NSError *error = nil;
        [converter convertToBuffer:output error:&error withInputFromBlock:^AVAudioBuffer *(AVAudioPacketCount count, AVAudioConverterInputStatus *status) {
            if (supplied) { *status = AVAudioConverterInputStatus_EndOfStream; return nil; }
            supplied = YES; *status = AVAudioConverterInputStatus_HaveData; return input;
        }];
        if (error || !output.frameLength) return NULL;
        return (__bridge_retained void *)output;
    }
}
void fa_hitsounds_sample_close(void *handle) { @autoreleasepool { AVAudioPCMBuffer *buffer = (__bridge_transfer AVAudioPCMBuffer *)handle; (void)buffer; } }
unsigned fa_hitsounds_sample_bytes(void *handle) { return [(__bridge AVAudioPCMBuffer *)handle frameLength] * sizeof(float); }
double fa_audio_host_time(void) { return [AVAudioTime secondsForHostTime:mach_absolute_time()]; }
int fa_hitsounds_schedule(void *handle, void *sample, double start, float volume) {
    FAMix *mix = ((__bridge FAHitEngine *)handle)->mix;
    unsigned write = atomic_load(&mix->write), next = (write + 1) % FA_QUEUE;
    if (next == atomic_load(&mix->read)) return 0;
    AVAudioPCMBuffer *buffer = (__bridge AVAudioPCMBuffer *)sample;
    mix->queue[write] = (FAHit){ buffer.floatChannelData[0], buffer.frameLength, start, volume, atomic_load(&mix->generation), false };
    atomic_store(&mix->lastStart, isnan(start) ? fa_audio_host_time() : start); atomic_store(&mix->lastDuration, buffer.frameLength / FA_RATE);
    atomic_store(&mix->write, next);
    return 1;
}
int fa_hitsounds_play(void *handle, void *sample, float volume) {
    return fa_hitsounds_schedule(handle, sample, NAN, volume);
}
void fa_hitsounds_stop(void *handle) {
    FAMix *mix = ((__bridge FAHitEngine *)handle)->mix;
    atomic_fetch_add(&mix->generation, 1); atomic_store(&mix->active, 0); atomic_store(&mix->lastStart, 0);
}
void fa_hitsounds_loop(void *handle, void *sample, float volume) {
    FAMix *mix = ((__bridge FAHitEngine *)handle)->mix;
    unsigned loopGeneration = atomic_fetch_add(&mix->loopGeneration, 1) + 1;
    if (!sample) return;
    unsigned write = atomic_load(&mix->write), next = (write + 1) % FA_QUEUE;
    if (next == atomic_load(&mix->read)) return;
    AVAudioPCMBuffer *buffer = (__bridge AVAudioPCMBuffer *)sample;
    mix->queue[write] = (FAHit){ buffer.floatChannelData[0], buffer.frameLength, fa_audio_host_time(), volume,
        atomic_load(&mix->generation), false, true, loopGeneration, 0 };
    atomic_store(&mix->lastStart, mix->queue[write].start);
    atomic_store(&mix->lastDuration, buffer.frameLength / FA_RATE);
    atomic_store(&mix->write, next);
}
void fa_hitsounds_pause_loop(void *handle, int paused) {
    atomic_store(&(((__bridge FAHitEngine *)handle)->mix->loopPaused), paused != 0);
}
void fa_hitsounds_volume(void *handle, float volume) {
    atomic_store(&(((__bridge FAHitEngine *)handle)->mix->volume), fmaxf(0, fminf(1, volume)));
}
unsigned fa_hitsounds_active(void *handle) {
    FAMix *mix = ((__bridge FAHitEngine *)handle)->mix;
    if (atomic_load(&mix->lastStart) == 0) return 0;
    return atomic_load(&mix->active) + (atomic_load(&mix->write) != atomic_load(&mix->read));
}
double fa_hitsounds_position(void *handle) {
    FAMix *mix = ((__bridge FAHitEngine *)handle)->mix;
    double start = atomic_load(&mix->lastStart);
    return start == 0 ? 0 : fmax(0, fmin(atomic_load(&mix->lastDuration), fa_audio_host_time() - start));
}
// Deterministic test entry point uses the exact render routine, before device muting.
void fa_hitsounds_render_test(void *handle, double time, unsigned frames, float *out) {
    render(((__bridge FAHitEngine *)handle)->mix, time, frames, out);
}

double fa_hitsounds_rendered_start(void *handle) { return atomic_load(&(((__bridge FAHitEngine *)handle)->mix->lastRenderedStart)); }
