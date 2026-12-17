using FruitsAtelier.App.Audio;
using FruitsAtelier.Core;
using NAudio.Wave.SampleProviders;
using NAudio.Wave;

static class HitsoundMixerTests
{
    public static void Run()
    {
        if (TestplayOutput.SelectPeriod(48000, 48, 144, 480) != 240 ||
            TestplayOutput.SelectPeriod(44100, 4, 48, 448) != 220 ||
            TestplayOutput.SelectPeriod(48000, 480, 480, 480) != 480 ||
            TestplayOutput.SelectPeriod(48000, 0, 1, 480) != 0 ||
            TestplayOutput.SelectPeriod(48000, 128, 512, 1024) != 0)
            throw new Exception("Testplay period selection ignored device bounds.");
        using (var live = new HitsoundPlayer())
        {
            var pcm = new float[960];
            live.Queue(new(CatchObjectKind.Fruit, null, .7f));
            live.MixLive(pcm, 0, 480, 2, 48000);
            if (pcm.All(v => v == 0) || Enumerable.Range(0, 480).Any(i => pcm[2*i] != pcm[2*i+1]))
                throw new Exception("Live hitsound resampling must feed both channels.");
            live.Stop(); Array.Clear(pcm);
            live.MixLive(pcm, 0, 480, 2, 48000);
            if (pcm.Any(v => v != 0)) throw new Exception("Live voices survived a stop.");
        }
        ByteAdapterBuffers();
        ScheduledMusic();
        SpeedChangeSession();
        IndependentVolume();
        AuditionWithoutMusic();
        ExclusiveAudition();
        TestplayMenuSamples();
        LibraryMusicLoop(LibraryMusic.Christmas, 2_016_000);
        LibraryMusicLoop(LibraryMusic.ChineseNewYear, 1_975_680);
        WaveformDecoding();
        UnavailableSamples();
        using var mixer = new HitsoundPlayer();
        var buffer = new float[4096];
        var sound = new Hitsound(CatchObjectKind.Fruit, null, .5f);
        var expected = HitsoundSamples.Create(sound);
        mixer.Queue(sound); mixer.Queue(sound);
        mixer.Read(buffer, 3, buffer.Length - 3);
        for (int i = 0; i < expected.Length; i++)
            if (Math.Abs(buffer[3 + i] - expected[i]) > .00001) throw new Exception("Concurrent samples or volume differ from reference PCM");
        if (buffer.Take(3).Any(v => v != 0) || buffer.Skip(3 + expected.Length).Any(v => v != 0)) throw new Exception("Mixer writes outside active sample boundaries");
        mixer.Queue(sound); mixer.Stop(); mixer.Read(buffer, 0, buffer.Length);
        if (buffer.Any(v => v != 0)) throw new Exception("Stopped voices still emit PCM");
        for (int i = 0; i < 64; i++) mixer.Queue(sound with { Volume = 1 });
        mixer.Read(buffer, 0, buffer.Length);
        if (buffer.Any(v => !float.IsFinite(v) || Math.Abs(v) > 1)) throw new Exception("Polyphonic mix clips outside valid PCM range");
        string path = Path.Combine(Path.GetTempPath(), "hitsound-" + Guid.NewGuid() + ".wav");
        try
        {
            File.WriteAllBytes(path, HitsoundSamples.CreateWave(CatchObjectKind.Droplet));
            mixer.Stop(); mixer.Queue(new(CatchObjectKind.Fruit, path, 1)); mixer.Read(buffer, 0, buffer.Length);
            var custom = HitsoundSamples.Create(CatchObjectKind.Droplet);
            for (int i = 0; i < custom.Length; i++)
                if (Math.Abs(buffer[i] - custom[i]) > .0001) throw new Exception("Custom WAV was not decoded as its own PCM");
        }
        finally { File.Delete(path); }
        mixer.Stop();
        var normal = HitsoundDefaults.Find(1, "hitnormal") ?? throw new Exception("Default hitnormal asset missing from build output");
        mixer.Queue(new(CatchObjectKind.Fruit, normal, 1)); mixer.Read(buffer, 0, buffer.Length);
        if (!buffer.Any(v => Math.Abs(v) > .001)) throw new Exception("Default normal-only note emitted silent PCM");
        Console.WriteLine("PASS Hitsound PCM mixing, volume, overlap, stop, clipping and custom WAV decoding");
    }

    private static void UnavailableSamples()
    {
        string root = Path.GetFullPath(Path.Combine("artifacts/tests/unavailable-audio", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        try
        {
            foreach (string name in new[] { "missing.wav", "invalid.wav", "locked.wav", "oversized.wav" })
            {
                string path = Path.Combine(root, name);
                if (name != "missing.wav") File.WriteAllBytes(path, name == "invalid.wav" ? [1, 2, 3] : HitsoundSamples.CreateWave(CatchObjectKind.Fruit));
                if (name == "oversized.wav") { using var large = File.OpenWrite(path); large.SetLength(16 * 1024 * 1024 + 1); }
                using var locked = name == "locked.wav" ? new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null;
                using var mixer = new HitsoundPlayer(createAuditionOutput: () => throw new Exception("Unavailable samples must not start an audio device"));
                var sound = new Hitsound(CatchObjectKind.Fruit, path, 1);
                var buffer = new float[4096];
                mixer.Queue(sound); mixer.Read(buffer, 0, buffer.Length);
                if (buffer.Any(v => v != 0)) throw new Exception(name + " produced fallback audio");
                if (mixer.PlayExclusiveAudition(sound) != 0) throw new Exception(name + " reported audition duration");
                mixer.PlayAudition(sound);
                mixer.Queue(sound with { FilePath = null });
                for (int i = 0; i < 64; i++) mixer.Queue(sound);
                mixer.Read(buffer, 0, buffer.Length);
                if (!buffer.Any(v => v != 0)) throw new Exception("Unavailable custom sound disabled subsequent built-in playback");
            }
        }
        finally { Directory.Delete(root, true); }
    }

    private static void ExclusiveAudition()
    {
        var output = new AuditionOutput();
        using var mixer = new HitsoundPlayer(createAuditionOutput: () => output);
        var sound = new Hitsound(CatchObjectKind.Fruit, null, .5f);
        mixer.PlayExclusiveAudition(sound);
        double duration = mixer.PlayExclusiveAudition(sound);
        var expected = HitsoundSamples.Create(sound);
        var bytes = new byte[(expected.Length + 8) * sizeof(float)];
        output.Source!.Read(bytes, 0, bytes.Length);
        var actual = new float[bytes.Length / sizeof(float)]; Buffer.BlockCopy(bytes, 0, actual, 0, bytes.Length);
        if (Math.Abs(duration - expected.Length * 1000d / HitsoundSamples.SampleRate) > .001
            || expected.Where((sample, i) => Math.Abs(sample * .5f - actual[i]) > .00001).Any())
            throw new Exception("Exclusive audition overlaps the preceding voice or reports an incorrect duration.");
        mixer.PlayExclusiveAudition(sound); mixer.Stop(); output.Source.Read(bytes, 0, bytes.Length);
        if (bytes.Any(b => b != 0)) throw new Exception("Stopped exclusive audition emits PCM.");
        Console.WriteLine("PASS Exclusive library audition replaces previous PCM and stops independently");
    }

    private static void TestplayMenuSamples()
    {
        var output = new AuditionOutput();
        using var mixer = new HitsoundPlayer(createAuditionOutput: () => output);
        foreach (string name in new[] { "menuhit", "menuclick", "pause-continue-click", "pause-retry-click", "pause-back-click" })
        {
            string path = HitsoundDefaults.FindInterface(name) ?? throw new Exception("Packaged osu interface sample is missing: " + name);
            mixer.Stop(); mixer.Prepare(new(CatchObjectKind.Fruit, path, 1, name));
            mixer.PlayAudition(new(CatchObjectKind.Fruit, path, 1, name));
            var bytes = new byte[44100 * 4]; output.Source!.Read(bytes, 0, bytes.Length);
            if (!bytes.Any(b => b != 0)) throw new Exception("Official interface sample decoded as silence: " + name);
        }
        string loopPath = HitsoundDefaults.FindInterface("pause-loop") ?? throw new Exception("Packaged pause loop missing");
        mixer.Stop(); mixer.SetMenuLoop(new(CatchObjectKind.Fruit, loopPath, 1, "pause-loop"));
        var block = new byte[44100 * 4];
        for (int i = 0; i < 12; i++)
        {
            output.Source!.Read(block, 0, block.Length);
            if (!block.Any(b => b != 0)) throw new Exception("Pause loop stopped before being dismissed");
        }
        mixer.SetMenuLoop(null); output.Source!.Read(block, 0, block.Length);
        if (!block.Take(8820 * 4).Any(b => b != 0) || block.Skip(8820 * 4).Any(b => b != 0))
            throw new Exception("Pause loop must fade out within 200 ms");
        mixer.SetMenuLoop(new(CatchObjectKind.Fruit, loopPath, 1, "pause-loop")); mixer.Volume = 0;
        output.Source.Read(block, 0, block.Length);
        if (block.Any(b => b != 0)) throw new Exception("Pause loop ignored effects volume");
        Console.WriteLine("PASS Official osu interface PCM, continuous pause loop, fade and volume");
    }

    private static void LibraryMusicLoop(Hitsound song, int samples)
    {
        var output = new AuditionOutput();
        using var music = new LibraryMusic(() => new HitsoundPlayer(createAuditionOutput: () => output),
            error => throw new Exception(error)) { Volume = .5f };
        using var track = new NVorbis.VorbisReader(song.FilePath!);
        if (track.Channels != 1 || track.SampleRate != HitsoundSamples.SampleRate || track.TotalSamples != samples)
            throw new Exception("Expected the complete Library loop at the mixer rate.");
        music.SetMinimized(true);
        music.Update(song);
        if (output.Source is not null) throw new Exception("A minimized Library must not start music.");
        music.SetMinimized(false);
        if (!SpinWait.SpinUntil(() => { music.Update(song); return output.PlaybackState == PlaybackState.Playing; }, 5000))
            throw new Exception("Library music never started.");
        byte[] cycle = new byte[track.TotalSamples * sizeof(float)], head = new byte[HitsoundSamples.SampleRate * sizeof(float)];
        int split = head.Length;
        output.Source!.Read(cycle, 0, split);
        music.SetMinimized(true);
        music.Update(song);
        output.Source.Read(head, 0, head.Length);
        if (head.Any(b => b != 0) || output.Disposed) throw new Exception("Minimizing must pause the Library loop in place.");
        music.SetMinimized(false);
        music.Update(song);
        output.Source.Read(cycle, split, cycle.Length - split);
        output.Source.Read(head, 0, head.Length);
        const int afterFade = 8820 * sizeof(float);
        if (!head.Any(b => b != 0) || !head.AsSpan(afterFade).SequenceEqual(cycle.AsSpan(afterFade, head.Length - afterFade)))
            throw new Exception("Restoring the Library must resume at the paused sample and preserve the loop boundary.");
        music.Volume = 0;
        output.Source.Read(head, 0, head.Length);
        if (head.Any(b => b != 0)) throw new Exception("Library music ignored song volume.");
        music.SetMinimized(true);
        music.Update(null);
        if (!output.Disposed) throw new Exception("Leaving the Library must release its playback device.");
        Console.WriteLine("PASS Library music decode, minimize, resume, loop boundary, volume and shutdown");
    }

    private static void AuditionWithoutMusic()
    {
        var output = new AuditionOutput();
        using var mixer = new HitsoundPlayer(createAuditionOutput: () => output);
        foreach (string name in new[] { "hitnormal", "hitfinish", "hitwhistle", "hitclap" })
        {
            mixer.Stop(); mixer.Volume = .5f;
            mixer.PlayAudition(new(CatchObjectKind.Fruit, HitsoundDefaults.Find(1, name), .7f, name));
            var bytes = new byte[16384];
            output.Source!.Read(bytes, 0, bytes.Length);
            if (output.PlaybackState != PlaybackState.Playing || !bytes.Any(b => b != 0))
                throw new Exception("Audition has no PCM without music: " + name);
            mixer.Stop(); output.Source.Read(bytes, 0, bytes.Length);
            if (bytes.Any(b => b != 0)) throw new Exception("Stopped audition still emits PCM.");
        }
        mixer.Dispose();
        if (!output.Disposed) throw new Exception("Audition device not released.");
        Console.WriteLine("PASS Four audition samples have independent output while music is paused");
    }

    private static void WaveformDecoding()
    {
        string path = Path.Combine(Path.GetTempPath(), "waveform-" + Guid.NewGuid() + ".wav");
        try
        {
            File.WriteAllBytes(path, HitsoundSamples.CreateWave(CatchObjectKind.Fruit));
            var wave = WaveformDecoder.Load(path, default).GetAwaiter().GetResult();
            if (wave.DurationMs < 60 || wave.DurationMs > 64 || wave.Peak(0, 64) < .2f)
                throw new Exception("WAV waveform has incorrect duration or amplitude.");
            wave = WaveformDecoder.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "quiet-tone.ogg"), default).GetAwaiter().GetResult();
            if (wave.DurationMs <= 0 || wave.Peak(0, wave.DurationMs) <= 0)
                throw new Exception("OGG waveform is empty.");
        }
        finally { File.Delete(path); }
        Console.WriteLine("PASS WAV and OGG waveform decoding without playback output");
    }

    private sealed class AuditionOutput : IWavePlayer
    {
        public IWaveProvider? Source;
        public WaveFormat OutputWaveFormat => Source?.WaveFormat ?? WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);
        public bool Disposed;
        public PlaybackState PlaybackState { get; private set; }
        public float Volume { get; set; } = 1;
        public event EventHandler<StoppedEventArgs>? PlaybackStopped { add { } remove { } }
        public void Init(IWaveProvider source) => Source = source;
        public void Play() => PlaybackState = PlaybackState.Playing;
        public void Pause() => PlaybackState = PlaybackState.Paused;
        public void Stop() => PlaybackState = PlaybackState.Stopped;
        public void Dispose() => Disposed = true;
    }

    private static void IndependentVolume()
    {
        using var mixer = new HitsoundPlayer();
        var sound = new Hitsound(CatchObjectKind.Fruit, null, .5f);
        var reference = HitsoundSamples.Create(sound);
        var buffer = new float[64];
        mixer.Queue(sound); mixer.Volume = .2f; mixer.Read(buffer, 0, buffer.Length);
        for (int i = 0; i < buffer.Length; i++)
            if (Math.Abs(buffer[i] - reference[i] * .1f) > .00001) throw new Exception("Live gain does not scale queued voices");
        mixer.Volume = 0; mixer.Read(buffer, 0, buffer.Length);
        if (buffer.Any(x => x != 0)) throw new Exception("Live gain did not mute active voices");
        mixer.Stop(); mixer.Schedule(sound, 0); mixer.Volume = .4f;
        float songGain = 0;
        var mixed = mixer.MixWithMusic(new PlaybackGain(new ConstantMusic(44100, 1), () => songGain), 0);
        mixed.Read(buffer, 0, buffer.Length);
        for (int i = 0; i < buffer.Length; i++)
            if (Math.Abs(buffer[i] - reference[i] * .2f) > .00001) throw new Exception("Song mute incorrectly mutes scheduled hitsounds");
        mixer.Stop(); songGain = .5f; mixer.Volume = 0;
        mixed.Read(buffer, 0, buffer.Length);
        if (buffer.Any(x => Math.Abs(x - .05f) > .00001)) throw new Exception("Hitsound mute or dynamic song gain changes music incorrectly");
        Console.WriteLine("PASS Independent live, scheduled and song gain updates without clock changes");
    }

    private static void ScheduledMusic()
    {
        foreach (int rate in new[] { 44100, 48000 })
        foreach (int channels in new[] { 1, 2 })
        foreach (double speed in new[] { .25, .5, .75, 1 })
        {
            using var mixer = new HitsoundPlayer();
            var sound = new Hitsound(CatchObjectKind.Fruit, null, .5f);
            var sample = HitsoundSamples.Create(sound);
            mixer.Schedule(sound, 537.25);
            var combined = mixer.MixWithMusic(new ConstantMusic(rate, channels), 500, speed);
            long hitFrame = (long)Math.Round(37.25 * rate / (1000 * speed));
            var buffer = new float[257 * channels + 6];
            for (int block = 0; block < 70; block++)
            {
                Array.Fill(buffer, .75f);
                int count = 257 * channels;
                if (combined.Read(buffer, 3, count) != count) throw new Exception("Mixed music read length changed");
                for (int i = 0; i < 257; i++)
                {
                    double position = (block * 257 + i - hitFrame) * 44100.0 / rate;
                    float expected = .1f;
                    if (position >= 0 && position < sample.Length)
                    {
                        int index = (int)position;
                        expected += (sample[index] + (sample[Math.Min(index + 1, sample.Length - 1)] - sample[index]) * (float)(position - index)) * sound.Volume;
                    }
                    for (int c = 0; c < channels; c++)
                        if (Math.Abs(buffer[3 + i * channels + c] - expected) > .00001f)
                            throw new Exception($"Scheduled hit differs from its music frame at {rate} Hz / {channels} channels");
                }
                if (buffer.Take(3).Concat(buffer.TakeLast(3)).Any(v => v != .75f)) throw new Exception("Scheduled mixer overwrote buffer boundaries");
            }
            mixer.Schedule(sound, 1000);
            mixer.Stop();
            var resumed = mixer.MixWithMusic(new ConstantMusic(rate, channels), 1000);
            resumed.Read(buffer, 0, channels * 257);
            if (buffer.Take(channels * 257).Any(v => v != .1f)) throw new Exception("Canceled future hit survived a new music session");
            mixer.Schedule(sound, 999);
            resumed.Read(buffer, 0, channels * 257);
            for (int i = 0; i < 257; i++)
            {
                double position = i * 44100d / rate;
                int index = (int)position;
                float attack = (sample[index] + (sample[Math.Min(index + 1, sample.Length - 1)] - sample[index]) * (float)(position - index)) * sound.Volume;
                for (int c = 0; c < channels; c++)
                    if (Math.Abs(buffer[i * channels + c] - (.1f + attack)) > .00001f)
                        throw new Exception("Late catch lost the beginning of its sample");
            }
            mixer.Stop();
            mixer.PlayImmediate(sound);
            resumed.Read(buffer, 0, channels * 257);
            for (int i = 0; i < 257; i++)
            {
                double position = i * 44100d / rate;
                int index = (int)position;
                float attack = (sample[index] + (sample[Math.Min(index + 1, sample.Length - 1)] - sample[index]) * (float)(position - index)) * sound.Volume;
                for (int c = 0; c < channels; c++)
                    if (Math.Abs(buffer[i * channels + c] - (.1f + attack)) > .00001f)
                        throw new Exception("Live catch was not mixed into the next music frames");
            }
            mixer.Stop();
            resumed.Read(buffer, 0, channels * 257);
            if (buffer.Take(channels * 257).Any(v => v != .1f)) throw new Exception("Live catch survived cancellation");
        }
        Console.WriteLine("PASS Timestamped hitsounds share music frames across buffer boundaries, sample rates, channels and cancellation");
    }

    private static void SpeedChangeSession()
    {
        foreach (double speed in new[] { .5, 1, 1.5 })
        {
            using var mixer = new HitsoundPlayer();
            var sound = new Hitsound(CatchObjectKind.Fruit, null, .5f);
            var sample = HitsoundSamples.Create(sound);
            var oldSession = mixer.MixWithMusic(new ConstantMusic(44100, 1), 0, .5);
            var elapsed = new float[44100 * 2];
            oldSession.Read(elapsed, 0, elapsed.Length);
            mixer.Schedule(sound, 1000);
            mixer.Schedule(sound, 1100);
            oldSession.Read(new float[441], 0, 441);

            var resumed = mixer.MixWithMusic(new ConstantMusic(44100, 1), 1005, speed);
            var output = new float[44100 * 3];
            resumed.Read(output, 0, output.Length);
            long attack = (long)Math.Round(95 * 44100 / (1000 * speed));
            for (int i = 0; i < output.Length; i++)
            {
                long position = i - attack;
                float expected = .1f + (position >= 0 && position < sample.Length ? sample[position] * sound.Volume : 0);
                if (Math.Abs(output[i] - expected) > .00001f)
                    throw new Exception($"Rebuilt {speed}x session misplaced a hit or emitted stale PCM in the break at frame {i}");
            }
        }
        Console.WriteLine("PASS Speed changes rebase future hits and discard prior attacks; following break has no hitsound PCM");
    }

    private sealed class ConstantMusic(int rate, int channels) : ISampleProvider
    {
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, channels);
        public int Read(float[] buffer, int offset, int count)
        {
            for (int i = offset; i < offset + count; i++) buffer[i] = .1f;
            return count;
        }
    }

    private static void ByteAdapterBuffers()
    {
        foreach (int sampleCount in new[] { 256, 4096 })
        foreach (int offset in new[] { 0, 12 })
        {
            using var mixer = new HitsoundPlayer();
            var adapter = new SampleToWaveProvider(mixer);
            var sound = new Hitsound(CatchObjectKind.Fruit, null, .5f);
            var samples = HitsoundSamples.Create(sound);
            int byteCount = sampleCount * sizeof(float);
            var buffer = Enumerable.Repeat((byte)0x5a, offset + byteCount + 12).ToArray();

            ReadAndCompare(null, 0);
            mixer.Queue(sound);
            for (int position = 0; position < samples.Length + sampleCount * 2; position += sampleCount)
                ReadAndCompare(samples, position);

            mixer.Queue(sound);
            ReadAndCompare(samples, 0);
            mixer.Stop();
            ReadAndCompare(null, 0);
            ReadAndCompare(null, 0);

            void ReadAndCompare(float[]? expected, int position)
            {
                if (adapter.Read(buffer, offset, byteCount) != byteCount)
                    throw new Exception("Hitsound byte adapter did not fill the requested buffer");
                for (int i = 0; i < sampleCount; i++)
                {
                    float value = expected is not null && position + i < expected.Length ? expected[position + i] * sound.Volume : 0;
                    float actual = BitConverter.ToSingle(buffer, offset + i * sizeof(float));
                    if (!float.IsFinite(actual) || Math.Abs(actual - value) > .00001f)
                        throw new Exception($"Hitsound byte adapter retained or altered PCM: count={sampleCount}, offset={offset}, position={position}, sample={i}, expected={value}, actual={actual}");
                }
                if (buffer.Take(offset).Concat(buffer.Skip(offset + byteCount)).Any(b => b != 0x5a))
                    throw new Exception("Hitsound byte adapter wrote outside the requested range");
            }
        }
        Console.WriteLine("PASS Hitsound byte adapter preserves PCM and clears reused buffers after voice completion and stop");
    }
}
