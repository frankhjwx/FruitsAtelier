#define _POSIX_C_SOURCE 200809L
#include <SDL.h>
#include <samplerate.h>
#include <sndfile.h>
#include <pthread.h>
#include <time.h>
#define MIN(a,b) ((a) < (b) ? (a) : (b))
#include "../../FruitsAtelier.Desktop/HitMixer.h"

enum { Channels = 2, Block = 2048, Ring = 32768, Streams = 16 };

typedef struct {
    SNDFILE *file;
    SF_INFO info;
    SRC_STATE *resampler;
    float source[Block * 8], stereo[Block * Channels];
} Decoder;

static Decoder *decoder_open(const char *path) {
    Decoder *d = calloc(1, sizeof(*d));
    if (!d) return NULL;
    d->file = sf_open(path, SFM_READ, &d->info);
    if (d->file && d->info.frames > 0 && d->info.channels >= 1 && d->info.channels <= 8
        && d->info.samplerate >= 8000 && d->info.samplerate <= 192000) return d;
    if (d->file) sf_close(d->file);
    free(d);
    return NULL;
}
void fa_waveform_close(Decoder *d) {
    if (d->resampler) src_delete(d->resampler);
    sf_close(d->file);
    free(d);
}
Decoder *fa_waveform_open(const char *path, int *rate, int *channels) {
    Decoder *d = decoder_open(path);
    if (d) { *rate = d->info.samplerate; *channels = d->info.channels; }
    return d;
}
int fa_waveform_read(Decoder *d, float *out, int count) {
    int frames = (int)sf_readf_float(d->file, out, count / d->info.channels);
    return frames == 0 && sf_error(d->file) ? -1 : frames * d->info.channels;
}

static int read_stereo(Decoder *d, float *out, int frames) {
    int channels = d->info.channels;
    if (channels == Channels) return (int)sf_readf_float(d->file, out, frames);
    int count = (int)sf_readf_float(d->file, d->source, frames);
    for (int i = 0; i < count; i++) {
        out[2*i] = d->source[i*channels];
        out[2*i+1] = d->source[i*channels + (channels > 1)];
    }
    return count;
}
static long decode_block(void *context, float **out) {
    Decoder *d = context;
    *out = d->stereo;
    return read_stereo(d, *out, Block);
}
static int decode(Decoder *d, float *out, int frames) {
    if (d->info.samplerate == (int)FA_RATE) return read_stereo(d, out, frames);
    if (!d->resampler) {
        int error;
        d->resampler = src_callback_new(decode_block, SRC_SINC_FASTEST, Channels, &error, d);
        if (!d->resampler) return -1;
    }
    long count = src_callback_read(d->resampler, FA_RATE / d->info.samplerate, frames, out);
    return count == 0 && src_error(d->resampler) ? -1 : (int)count;
}

typedef struct {
    Decoder *decoder;
    float ring[Ring * Channels];
    _Atomic unsigned read, write;
    _Atomic float volume;
    double position, start, speed, duration;
    bool playing, monitor;
    float previous;
    unsigned observed, first, last, crossings;
    _Atomic double onset, frequency;
} Music;

typedef struct { unsigned frames; float data[]; } Sample;

// SDL supplies one sample clock for all players, including auditions. Muting is
// applied after observing decoded samples and before they reach the device.
static SDL_AudioDeviceID device;
static pthread_mutex_t lifecycle = PTHREAD_MUTEX_INITIALIZER;
static Music *songs[Streams];
static FAMix *banks[Streams];
static int users;
// The editor schedules 225 ms of map time ahead. At 1.5x that leaves
// 50 ms to deliver each event even with a 100 ms device queue.
static const double MaxQueueSeconds = .100;
static _Atomic double submittedThrough, clockOffset;

static double monotonic(void) {
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return ts.tv_sec + ts.tv_nsec / 1e9;
}
double fa_audio_host_time(void) {
    double end = atomic_load(&submittedThrough);
    return fmin(end, monotonic() + atomic_load(&clockOffset));
}
static void observe(Music *m, float value, double time) {
    if (!m->observed) {
        if (fabsf(value) < .0001f) return;
        atomic_store(&m->onset, time);
    }
    if (m->previous <= 0 && value > 0) {
        if (!m->crossings++) m->first = m->observed;
        m->last = m->observed;
    }
    m->previous = value;
    m->observed++;
}
static void render_music(Music *m, double time, unsigned frames, float *out) {
    double start = m->start + fmax(0, -m->position) / m->speed;
    int offset = (int)llround(fmin(frames, fmax(0, (start - time) * FA_RATE)));
    unsigned read = atomic_load(&m->read), available = atomic_load(&m->write) - read;
    float gain = atomic_load(&m->volume);
    for (unsigned i = offset; i < frames && available; i++, read++, available--) {
        const float *sample = &m->ring[Channels * (read % Ring)];
        if (m->monitor) observe(m, sample[0], time + i / FA_RATE);
        out[2*i] += gain * sample[0];
        out[2*i+1] += gain * sample[1];
    }
    if (m->monitor && m->last > m->first)
        atomic_store(&m->frequency, (m->crossings - 1) * FA_RATE / (m->last - m->first));
    atomic_store(&m->read, read);
}
static void output(void *unused, Uint8 *bytes, int size) {
    (void)unused;
    float *out = (float *)bytes;
    unsigned frames = size / (Channels * sizeof(float));
    double time = atomic_load(&submittedThrough);
    double end = time + frames / FA_RATE;
    // PulseAudio can request many blocks together on wake. Interpolate across
    // that queue while bounding the clock by the actual submitted samples.
    double now = monotonic();
    double position = fmax(end - MaxQueueSeconds, fmin(time, now + atomic_load(&clockOffset)));
    atomic_store(&clockOffset, position - now);
    atomic_store(&submittedThrough, end);
    memset(bytes, 0, size);
    for (int s = 0; s < Streams; s++) {
        Music *m = songs[s];
        if (m && m->playing) render_music(m, time, frames, out);
        if (!banks[s]) continue;
        float mono[Block];
        for (unsigned i = 0; i < frames; i += Block) {
            unsigned part = MIN(frames - i, Block);
            render(banks[s], time + i / FA_RATE, part, mono);
            for (unsigned f = 0; f < part; f++) {
                out[2*(i+f)] += mono[f];
                out[2*(i+f)+1] += mono[f];
            }
        }
    }
    for (unsigned i = 0; i < frames * Channels; i++) out[i] = fmaxf(-1, fminf(1, out[i]));
}

static bool attach(Music *song, FAMix *bank) {
    pthread_mutex_lock(&lifecycle);
    if (!users) {
        if (SDL_InitSubSystem(SDL_INIT_AUDIO) != 0) goto fail;
        SDL_AudioSpec spec = { .freq = (int)FA_RATE, .channels = Channels, .format = AUDIO_F32SYS, .samples = 512, .callback = output };
        device = SDL_OpenAudioDevice(NULL, 0, &spec, NULL, 0);
        if (!device) { SDL_QuitSubSystem(SDL_INIT_AUDIO); goto fail; }
        atomic_store(&clockOffset, 0);
        atomic_store(&submittedThrough, monotonic());
    }
    SDL_LockAudioDevice(device);
    for (int i = 0; i < Streams; i++) {
        if (songs[i] || banks[i]) continue;
        songs[i] = song;
        banks[i] = bank;
        SDL_UnlockAudioDevice(device);
        if (!users++) SDL_PauseAudioDevice(device, 0);
        pthread_mutex_unlock(&lifecycle);
        return true;
    }
    SDL_UnlockAudioDevice(device);
fail:
    pthread_mutex_unlock(&lifecycle);
    return false;
}
static void detach(Music *song, FAMix *bank) {
    pthread_mutex_lock(&lifecycle);
    if (users) {
        SDL_LockAudioDevice(device);
        for (int i = 0; i < Streams; i++) {
            if (songs[i] == song && banks[i] == bank) {
                songs[i] = NULL;
                banks[i] = NULL;
                users--;
                break;
            }
        }
        SDL_UnlockAudioDevice(device);
        if (!users) { SDL_CloseAudioDevice(device); SDL_QuitSubSystem(SDL_INIT_AUDIO); device = 0; }
    }
    pthread_mutex_unlock(&lifecycle);
}

Music *fa_audio_open(const char *path, char *message, int capacity) {
    Decoder *d = decoder_open(path);
    if (!d) { snprintf(message, capacity, "%s", sf_strerror(NULL)); return NULL; }
    Music *m = calloc(1, sizeof(*m));
    if (!m || !attach(m, NULL)) {
        snprintf(message, capacity, "%s", SDL_GetError());
        fa_waveform_close(d);
        free(m);
        return NULL;
    }
    m->decoder = d;
    m->duration = (double)d->info.frames / d->info.samplerate;
    m->speed = 1;
    atomic_store(&m->volume, 1);
    return m;
}
void fa_audio_close(Music *m) {
    detach(m, NULL);
    fa_waveform_close(m->decoder);
    free(m);
}
void fa_audio_volume(Music *m, float volume) { atomic_store(&m->volume, volume); }
double fa_audio_device_time(Music *m) { (void)m; return fa_audio_host_time(); }
double fa_audio_duration(Music *m) { return m->duration; }
int fa_audio_channels(Music *m) { (void)m; return Channels; }
int fa_audio_sample_rate(Music *m) { (void)m; return (int)FA_RATE; }
void fa_audio_rate(Music *m, float speed, int pitch) { (void)pitch; m->speed = speed; }
double fa_audio_position(Music *m) {
    if (!m->playing) return m->position;
    return fmin(m->duration, m->position + fmax(0, fa_audio_host_time() - m->start) * m->speed);
}
int fa_audio_playing(Music *m) { return m->playing && fa_audio_position(m) < m->duration; }
void fa_audio_pause(Music *m) {
    SDL_LockAudioDevice(device);
    m->position = fa_audio_position(m);
    m->playing = false;
    SDL_UnlockAudioDevice(device);
}
int fa_audio_rearm(Music *m, double seconds) {
    fa_audio_pause(m);
    m->position = fmin(seconds, m->duration);
    atomic_store(&m->read, 0);
    atomic_store(&m->write, 0);
    Decoder *d = m->decoder;
    if (d->resampler) src_reset(d->resampler);
    return sf_seek(d->file, llround(fmax(0, m->position) * d->info.samplerate), SEEK_SET) >= 0;
}
void fa_audio_seek(Music *m, double seconds) { fa_audio_rearm(m, seconds); }
int fa_audio_read(Music *m, float *out, int frames) {
    if (frames <= 0 || frames > Block) return -1;
    int n = decode(m->decoder, out, frames);
    return n == 0 && sf_error(m->decoder->file) ? -1 : n;
}
double fa_audio_buffered(Music *m) {
    return (atomic_load(&m->write) - atomic_load(&m->read)) / FA_RATE;
}
void fa_audio_enqueue(Music *m, const float *input, int frames) {
    unsigned write = atomic_load(&m->write);
    if (frames <= 0 || (unsigned)frames > Ring - (write - atomic_load(&m->read))) return;
    unsigned index = write % Ring;
    int first = MIN(frames, Ring - (int)index);
    memcpy(m->ring + index * Channels, input, first * Channels * sizeof(float));
    memcpy(m->ring, input + first * Channels, (frames - first) * Channels * sizeof(float));
    atomic_store(&m->write, write + frames);
}
int fa_audio_play_at(Music *m, double time) {
    SDL_LockAudioDevice(device);
    m->start = time;
    m->observed = m->crossings = m->first = m->last = 0;
    m->previous = 0;
    atomic_store(&m->onset, 0);
    atomic_store(&m->frequency, 0);
    m->playing = true;
    SDL_UnlockAudioDevice(device);
    return 1;
}
void fa_audio_monitor(Music *m) { m->monitor = true; }
double fa_audio_rendered_onset(Music *m) { return atomic_load(&m->onset); }
double fa_audio_rendered_frequency(Music *m) { return atomic_load(&m->frequency); }

Sample *fa_hitsounds_sample(const char *path) {
    Decoder *d = decoder_open(path);
    if (!d) return NULL;
    Sample *sample = NULL;
    const unsigned limit = 16 * 1024 * 1024 / sizeof(float);
    double length = ceil((double)d->info.frames * FA_RATE / d->info.samplerate);
    if (length > limit || d->info.frames > limit / d->info.channels) goto done;
    unsigned capacity = (unsigned)length;
    sample = calloc(1, sizeof(*sample) + capacity * sizeof(float));
    if (!sample) goto done;
    float stereo[Block * Channels];
    while (sample->frames < capacity) {
        int frames = decode(d, stereo, MIN(capacity - sample->frames, Block));
        if (frames <= 0) break;
        for (int i = 0; i < frames; i++) sample->data[sample->frames++] = .5f * (stereo[2*i] + stereo[2*i+1]);
    }
    if (!sample->frames || sf_error(d->file)) { free(sample); sample = NULL; }
done:
    fa_waveform_close(d);
    return sample;
}
void fa_hitsounds_sample_close(Sample *sample) { free(sample); }
unsigned fa_hitsounds_sample_bytes(Sample *sample) { return sample->frames * sizeof(float); }

FAMix *fa_hitsounds_open(int muted) {
    FAMix *mix = calloc(1, sizeof(*mix));
    if (!mix) return NULL;
    mix->muted = muted > 0;
    atomic_store(&mix->volume, 1);
    if (muted >= 0 && !attach(NULL, mix)) { free(mix); return NULL; }
    return mix;
}
void fa_hitsounds_close(FAMix *mix) {
    detach(NULL, mix);
    free(mix);
}
static int submit(FAMix *mix, Sample *sample, double start, float volume, bool loop, unsigned loopGeneration) {
    unsigned write = atomic_load(&mix->write), next = (write + 1) % FA_QUEUE;
    if (next == atomic_load(&mix->read)) return 0;
    mix->queue[write] = (FAHit){ .data = sample->data, .length = sample->frames, .start = start,
        .volume = volume, .generation = atomic_load(&mix->generation), .loop = loop, .loopGeneration = loopGeneration };
    atomic_store(&mix->lastStart, isnan(start) ? fa_audio_host_time() : start);
    atomic_store(&mix->lastDuration, sample->frames / FA_RATE);
    atomic_store(&mix->write, next);
    return 1;
}
int fa_hitsounds_schedule(FAMix *mix, Sample *sample, double time, float volume) {
    return submit(mix, sample, time, volume, false, 0);
}
int fa_hitsounds_play(FAMix *mix, Sample *sample, float volume) {
    return submit(mix, sample, NAN, volume, false, 0);
}
void fa_hitsounds_loop(FAMix *mix, Sample *sample, float volume) {
    unsigned version = atomic_fetch_add(&mix->loopGeneration, 1) + 1;
    if (sample) submit(mix, sample, fa_audio_host_time(), volume, true, version);
}
void fa_hitsounds_stop(FAMix *mix) {
    atomic_fetch_add(&mix->generation, 1);
    atomic_store(&mix->active, 0);
    atomic_store(&mix->lastStart, 0);
}
void fa_hitsounds_pause_loop(FAMix *mix, int paused) { atomic_store(&mix->loopPaused, paused != 0); }
void fa_hitsounds_volume(FAMix *mix, float volume) { atomic_store(&mix->volume, volume); }
unsigned fa_hitsounds_active(FAMix *mix) {
    if (atomic_load(&mix->lastStart) == 0) return 0;
    return atomic_load(&mix->active) + (atomic_load(&mix->write) != atomic_load(&mix->read));
}
double fa_hitsounds_position(FAMix *mix) {
    double start = atomic_load(&mix->lastStart);
    return start == 0 ? 0 : fmax(0, fmin(atomic_load(&mix->lastDuration), fa_audio_host_time() - start));
}
double fa_hitsounds_rendered_start(FAMix *mix) { return atomic_load(&mix->lastRenderedStart); }
void fa_hitsounds_render_test(FAMix *mix, double time, unsigned frames, float *out) {
    render(mix, time, frames, out);
}
