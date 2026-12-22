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
    internal double EstimatedMB => Seconds * (Kbps + (HasAudio ? 192 : 0)) / 8000;
    internal bool Includes(RecordingSound sound) => sound.Storyboard ? Samples : Hitsounds;
}

internal readonly record struct RecordingSound(double TimeMs, Hitsound Sound, bool Storyboard);
internal sealed record RecordingProgress(int Pass, int Frame, int Total, double Elapsed)
{
    internal double Fraction(int passes) => Pass == 0 ? 0 : (Pass - 1 + (double)Frame / Total) / passes;
    internal double? Remaining(int passes) => Frame >= 3 && Elapsed >= .5
        ? Elapsed / Frame * ((passes - Pass + 1d) * Total - Frame) : null;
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
            string? song = settings.Music && !string.IsNullOrEmpty(music) ? music : null;
            bool effects = settings.HasAudio && (song is null || sounds.Any(settings.Includes));
            if (effects) MixEffects(encoder, work, settings, sounds, token);
            using var surface = create(settings.Width, settings.Height);
            var pixels = new byte[checked(settings.Width * settings.Height * 4)];
            for (int pass = 1; pass <= settings.Passes; pass++)
            {
                bool final = pass == settings.Passes;
                var args = new List<string> { "-f", "rawvideo", "-pix_fmt", "bgra", "-s", $"{settings.Width}x{settings.Height}",
                    "-r", settings.Fps.ToString(CultureInfo.InvariantCulture), "-i", "pipe:0" };
                if (final && settings.HasAudio)
                {
                    if (song is not null)
                        args.AddRange(["-ss", (settings.StartMs / 1000).ToString("0.######", CultureInfo.InvariantCulture),
                            "-protocol_whitelist", "file", "-i", Path.GetFullPath(song)]);
                    if (effects) args.AddRange(["-f", "f32le", "-ar", "44100", "-ac", "1", "-i", "effects.pcm"]);
                }
                args.AddRange(["-map", "0:v:0", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "fast",
                    "-b:v", $"{settings.Kbps}k"]);
                if (settings.TwoPass)
                    args.AddRange(["-pass", pass.ToString(CultureInfo.InvariantCulture), "-passlogfile", "pass"]);
                if (final)
                {
                    if (settings.HasAudio)
                    {
                        string mix = song is not null && effects
                            ? "[1:a:0][2:a:0]amix=inputs=2:normalize=0,volume=0.75,apad[a]"
                            : "[1:a:0]apad[a]";
                        args.AddRange(["-filter_complex", mix, "-map", "[a]", "-c:a", "aac", "-b:a", "192k", "-ac", "2"]);
                    }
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

    private static void Execute(string exe, string work, List<string> arguments, Action<Stream>? write, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(exe) { WorkingDirectory = work, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardError = true };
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
            process.WaitForExit();
            token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0) throw new InvalidOperationException(errors.GetAwaiter().GetResult().Trim());
        }
        finally { Stop(); process.WaitForExit(); }
    }

    private static void MixEffects(string encoder, string work, RecordingOptions settings, RecordingSound[] events, CancellationToken token)
    {
        const int rate = HitsoundSamples.SampleRate;
        var cache = new Dictionary<Hitsound, float[]>();
        long cachedBytes = 0;
        float[] Samples(Hitsound sound)
        {
            var key = sound with { Volume = 1 };
            if (cache.TryGetValue(key, out var found)) return found;
            float[] samples;
            if (sound.FilePath is null) samples = HitsoundSamples.Create(sound);
            else
            {
                string source = Path.GetFullPath(sound.FilePath);
                if (sound.Data is { } data)
                {
                    source = Path.Combine(work, "sample" + Path.GetExtension(source));
                    File.WriteAllBytes(source, data);
                }
                Execute(encoder, work, ["-protocol_whitelist", "file", "-i", source, "-vn", "-t", "95",
                    "-ar", "44100", "-ac", "1", "-f", "f32le", "sample.pcm"], null, token);
                samples = MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(Path.Combine(work, "sample.pcm"))).ToArray();
            }
            if (cachedBytes + samples.LongLength * 4 > 256L * 1024 * 1024) { cache.Clear(); cachedBytes = 0; }
            cachedBytes += samples.LongLength * 4;
            return cache[key] = samples;
        }

        // A sample started before the in-point can still overlap the exported interval.
        long Offset(double time) => (long)Math.Round((time - settings.StartMs) * rate / 1000);
        var voices = new List<(long Start, float[] Pcm, float Volume)>();
        using var output = File.Create(Path.Combine(work, "effects.pcm"));
        var block = new float[8192];
        int next = 0;
        long length = (long)Math.Ceiling(settings.Seconds * rate);
        for (long start = 0; start < length; start += block.Length)
        {
            token.ThrowIfCancellationRequested();
            int count = (int)Math.Min(block.Length, length - start);
            Array.Clear(block);
            while (next < events.Length && Offset(events[next].TimeMs) < start + count)
            {
                var item = events[next++];
                long at = Offset(item.TimeMs);
                if (!settings.Includes(item) || at < -95 * rate || item.Sound.Volume <= 0) continue;
                var samples = Samples(item.Sound);
                if (at + samples.Length > start) voices.Add((at, samples, item.Sound.Volume));
            }
            for (int v = voices.Count - 1; v >= 0; v--)
            {
                var (at, samples, gain) = voices[v];
                long end = at + samples.Length;
                for (long i = Math.Max(at, start); i < Math.Min(end, start + count); i++)
                    block[i - start] += samples[i - at] * gain;
                if (end <= start + count) voices.RemoveAt(v);
            }
            output.Write(MemoryMarshal.AsBytes(block.AsSpan(0, count)));
        }
    }
}
