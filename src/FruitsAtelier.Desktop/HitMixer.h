#pragma once
#include <stdbool.h>
#include <math.h>
#include <string.h>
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

// The audio callback performs bounded PCM mixing only: no allocation, I/O, locks.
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
