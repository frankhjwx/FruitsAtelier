using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Media;

internal sealed record RecordingOptions : RecordingPreferences
{
    internal RecordingOptions(RecordingPreferences preferences) : base(preferences)
    {
        Kbps = Math.Clamp(Kbps, 500, 100000);
        Dim = Math.Clamp(Dim, 0, 100);
        GameplayDim = Math.Clamp(GameplayDim, 0, 100);
    }
    internal double StartMs { get; init; }
    internal double EndMs { get; init; }
    internal int Passes => TwoPass ? 2 : 1;
    internal double Seconds => (EndMs - StartMs) / 1000;
    internal int FrameCount => checked((int)Math.Ceiling((EndMs - StartMs) * Fps / 1000 - 1e-9));
    internal double FrameTime(int index) => StartMs + index * 1000d / Fps;
    internal bool HasAudio => Music || Hitsounds || Samples;
    internal const int AudioKbps = 192;
    internal double EstimatedMB => Seconds * (Kbps + (HasAudio ? AudioKbps : 0)) / 8000;
    internal bool Includes(RecordingSound sound) => sound.Storyboard ? Samples : Hitsounds;
}

internal readonly record struct RecordingSound(double TimeMs, Hitsound Sound, bool Storyboard);
internal sealed record RecordingProgress(int Pass, int Frame, int Total, double Elapsed)
{
    internal double Fraction(int passes) => Total <= 0 ? 0 : Pass == 0
        ? (double)Frame / Total : (Pass - 1 + (double)Frame / Total) / passes;
    internal double? Remaining(int passes)
    {
        if (Frame < 3 || Elapsed < (Pass == 0 ? .25 : .5)) return null;
        double remaining = Pass == 0 ? Total - Frame : (passes - Pass + 1d) * Total - Frame;
        return Elapsed / Frame * remaining;
    }
}

internal interface IRecordingSurface : IDisposable
{
    bool Render(Func<ICanvas, bool> draw, byte[] pixels);
}

internal static class RecordingExport
{
    internal static string? FindEncoder()
    {
        string file = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        string bundled = Path.Combine(AppContext.BaseDirectory, file);
        if (File.Exists(bundled)) return bundled;
        var directories = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).AsEnumerable();
        if (OperatingSystem.IsMacOS()) directories = directories.Concat(["/opt/homebrew/bin", "/usr/local/bin"]);
        foreach (string entry in directories)
        {
            string directory = entry.Trim('"');
            if (!Path.IsPathFullyQualified(directory)) continue;
            string path = Path.Combine(directory, file);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    internal static void Run(string destination, RecordingOptions settings, string? music, RecordingSound[] sounds,
        Func<int, int, IRecordingSurface> create, Func<ICanvas, double, bool> draw,
        Action<RecordingProgress> report, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string encoder = FindEncoder() ?? throw new InvalidOperationException(L.Get("recording.missing"));
        if (!Path.GetExtension(destination).Equals(".mp4", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(destination);
        destination = Path.GetFullPath(destination);
        string partial = Path.Combine(Path.GetDirectoryName(destination)!, $".{Guid.NewGuid():N}.mp4");
        string work = Directory.CreateTempSubdirectory("FruitsAtelier-").FullName;
        try
        {
            float gain = 1;
            if (settings.HasAudio)
            {
                void Mix(Stream? audio) => gain = MixAudio(encoder, work, settings, audio, sounds, report, token);
                if (settings.Music && !string.IsNullOrEmpty(music))
                    DecodeStereo(encoder, work, music, settings.StartMs, settings.Seconds, Mix, token);
                else Mix(null);
            }
            using var surface = create(settings.Width, settings.Height);
            var pixels = new byte[checked(settings.Width * settings.Height * 4)];
            for (int pass = 1; pass <= settings.Passes; pass++)
            {
                bool final = pass == settings.Passes;
                var args = new List<string> { "-f", "rawvideo", "-pix_fmt", "bgra", "-s", $"{settings.Width}x{settings.Height}",
                    "-r", settings.Fps.ToString(CultureInfo.InvariantCulture), "-i", "pipe:0" };
                if (final && settings.HasAudio)
                    args.AddRange(["-f", "f32le", "-ar", SampleRate, "-ac", "2", "-i", "mix.pcm"]);
                args.AddRange(["-map", "0:v:0", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "fast",
                    "-b:v", $"{settings.Kbps}k"]);
                if (settings.TwoPass)
                    args.AddRange(["-pass", pass.ToString(CultureInfo.InvariantCulture), "-passlogfile", "pass"]);
                if (final)
                {
                    if (settings.HasAudio)
                        args.AddRange(["-map", "1:a:0", "-af", "volume=" + gain.ToString("R", CultureInfo.InvariantCulture),
                            "-c:a", "aac", "-b:a", $"{RecordingOptions.AudioKbps}k"]);
                    args.AddRange(["-t", settings.Seconds.ToString("0.######", CultureInfo.InvariantCulture),
                        "-movflags", "+faststart", partial]);
                }
                else args.AddRange(["-f", "null", "-"]);
                int count = settings.FrameCount;
                report(new(pass, 0, count, 0));
                Execute(encoder, work, args, input =>
                {
                    var timer = Stopwatch.StartNew();
                    double time = 0;
                    bool DrawFrame(ICanvas canvas) => draw(canvas, time);
                    for (int frame = 0; frame < count; frame++)
                    {
                        token.ThrowIfCancellationRequested();
                        time = settings.FrameTime(frame);
                        long began = timer.ElapsedMilliseconds;
                        while (!surface.Render(DrawFrame, pixels))
                        {
                            token.ThrowIfCancellationRequested();
                            if (timer.ElapsedMilliseconds - began > 30000) throw new TimeoutException(L.Get("media.loading"));
                            Thread.Sleep(2);
                        }
                        input.Write(pixels);
                        report(new(pass, frame + 1, count, timer.Elapsed.TotalSeconds));
                    }
                }, token);
            }
            token.ThrowIfCancellationRequested();
            File.Move(partial, destination, overwrite: true);
        }
        finally
        {
            try { File.Delete(partial); } catch (IOException) { }
            try { Directory.Delete(work, recursive: true); } catch (IOException) { }
        }
    }

    private static void Execute(string exe, string work, List<string> arguments, Action<Stream>? write,
        CancellationToken token, Action<Stream>? read = null)
    {
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(exe) { WorkingDirectory = work, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = read is not null };
        foreach (string arg in new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-y" }.Concat(arguments))
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        void Stop()
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) when (process.HasExited) { }
        }
        using var cancel = token.Register(Stop);
        try
        {
            try
            {
                using var input = process.StandardInput.BaseStream;
                write?.Invoke(input);
            }
            catch (IOException) when (process.HasExited && process.ExitCode != 0) { }
            if (read is not null)
            {
                var output = process.StandardOutput.BaseStream;
                read(output);
                output.CopyTo(Stream.Null);
            }
            process.WaitForExit();
            token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0) throw new InvalidOperationException(errors.GetAwaiter().GetResult().Trim());
        }
        finally { Stop(); process.WaitForExit(); }
    }

    private const int Rate = HitsoundSamples.SampleRate;
    private const int MaxSampleSeconds = 95;
    private static readonly string SampleRate = Rate.ToString(CultureInfo.InvariantCulture);

    internal static void DecodeStereo(string encoder, string work, string path, double startMs, double seconds,
        Action<Stream> read, CancellationToken token)
    {
        Execute(encoder, work, ["-ss", (startMs / 1000).ToString("0.######", CultureInfo.InvariantCulture),
            "-protocol_whitelist", "file", "-i", Path.GetFullPath(path), "-map", "0:a:0",
            "-t", seconds.ToString("0.######", CultureInfo.InvariantCulture),
            "-ar", SampleRate, "-ac", "2", "-f", "f32le", "pipe:1"], null, token, read);
    }

    private static float MixAudio(string encoder, string work, RecordingOptions settings, Stream? music,
        RecordingSound[] events, Action<RecordingProgress> report, CancellationToken token)
    {
        long Offset(double time) => (long)Math.Round((time - settings.StartMs) * Rate / 1000);
        long length = (long)Math.Ceiling(settings.Seconds * Rate);
        bool Included(RecordingSound item) => settings.Includes(item) && item.Sound.Volume > 0
            && Offset(item.TimeMs) >= -MaxSampleSeconds * Rate && Offset(item.TimeMs) < length;
        static Hitsound Key(Hitsound sound) => sound.FilePath is null ? sound with { Volume = 1 }
            : new(CatchObjectKind.Fruit, sound.FilePath, 1, Data: sound.Data);

        // Closely spaced notes reuse samples. Count distinct decodes plus timeline work for the preparation ETA.
        var outstanding = events.Where(Included).Select(item => Key(item.Sound)).ToHashSet();
        int files = outstanding.Count;
        int total = files + (int)Math.Ceiling(settings.Seconds);
        var timer = Stopwatch.StartNew();
        void Report(long frame) => report(new(0, files - outstanding.Count + (int)(frame / Rate), total, timer.Elapsed.TotalSeconds));
        Report(0);

        var cache = new Dictionary<Hitsound, float[]>();
        long cachedBytes = 0;
        var voices = new List<(long Start, float[] Pcm, float Volume)>();
        using var output = File.Create(Path.Combine(work, "mix.pcm"));
        var block = new float[8192 * 2];
        int next = 0;
        float peak = 0;
        for (long start = 0; start < length; start += block.Length / 2)
        {
            token.ThrowIfCancellationRequested();
            int count = (int)Math.Min(block.Length / 2, length - start);
            var stereo = block.AsSpan(0, count * 2);
            var bytes = MemoryMarshal.AsBytes(stereo);
            int read = music?.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) ?? 0;
            bytes[read..].Clear();
            while (next < events.Length && Offset(events[next].TimeMs) < start + count)
            {
                var item = events[next++];
                if (!Included(item)) continue;
                long at = Offset(item.TimeMs);
                var key = Key(item.Sound);
                if (!cache.TryGetValue(key, out var samples))
                {
                    samples = DecodeEffect(encoder, work, item.Sound, token);
                    if (cachedBytes + samples.LongLength * sizeof(float) > 256L * 1024 * 1024) { cache.Clear(); cachedBytes = 0; }
                    cachedBytes += samples.LongLength * sizeof(float);
                    cache[key] = samples;
                    if (outstanding.Remove(key)) Report(start);
                }
                if (at + samples.Length / 2 > start) voices.Add((at, samples, item.Sound.Volume));
            }
            for (int v = voices.Count - 1; v >= 0; v--)
            {
                var (at, samples, gain) = voices[v];
                long end = at + samples.Length / 2;
                int dest = (int)Math.Max(0, at - start) * 2;
                int src = (int)Math.Max(0, start - at) * 2;
                int size = Math.Min(stereo.Length - dest, samples.Length - src);
                for (int i = 0; i < size; i++) stereo[dest + i] += samples[src + i] * gain;
                if (end <= start + count) voices.RemoveAt(v);
            }
            foreach (float sample in stereo) peak = Math.Max(peak, Math.Abs(sample));
            output.Write(bytes);
            Report(start + count);
        }
        report(new(0, total, total, timer.Elapsed.TotalSeconds));
        // A shared gain leaves 1 dB of AAC headroom without changing stereo balance or pumping between hits.
        return peak > .89f ? .89f / peak : 1;
    }

    private static float[] DecodeEffect(string encoder, string work, Hitsound sound, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (sound.FilePath is null) return Stereo(HitsoundSamples.Create(sound));
        string source = Path.GetFullPath(sound.FilePath);
        if (Path.GetExtension(source).Equals(".ogg", StringComparison.OrdinalIgnoreCase))
        {
            // Maps can use hundreds of short Vorbis samples. Decode these without a process per file.
            try
            {
                using var reader = sound.Data is { } bytes
                    ? new NVorbis.VorbisReader(new MemoryStream(bytes, writable: false), true)
                    : new NVorbis.VorbisReader(source);
                if (reader.SampleRate == Rate && reader.Channels is 1 or 2 && reader.TotalSamples > 0)
                {
                    reader.ClipSamples = false;
                    var pcm = new float[(int)Math.Min(reader.TotalSamples, MaxSampleSeconds * Rate) * reader.Channels];
                    int used = 0;
                    while (used < pcm.Length)
                    {
                        token.ThrowIfCancellationRequested();
                        int read = reader.ReadSamples(pcm, used, Math.Min(16384, pcm.Length - used));
                        if (read == 0) break;
                        used += read;
                    }
                    if (used != pcm.Length) Array.Resize(ref pcm, used);
                    return reader.Channels == 1 ? Stereo(pcm) : pcm;
                }
            }
            catch (Exception error) when (error is InvalidDataException or InvalidOperationException or ArgumentException or NotSupportedException)
            {
                // FFmpeg handles other Ogg streams and resampling.
            }
        }
        if (sound.Data is { } data)
        {
            source = Path.Combine(work, "sample" + Path.GetExtension(source));
            File.WriteAllBytes(source, data);
        }
        using var buffer = new MemoryStream();
        DecodeStereo(encoder, work, source, 0, MaxSampleSeconds, stream => stream.CopyTo(buffer), token);
        return MemoryMarshal.Cast<byte, float>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)).ToArray();
    }

    private static float[] Stereo(float[] mono)
    {
        var samples = new float[mono.Length * 2];
        for (int i = 0; i < mono.Length; i++)
            samples[2 * i] = samples[2 * i + 1] = mono[i] * .70710678f;
        return samples;
    }
}
