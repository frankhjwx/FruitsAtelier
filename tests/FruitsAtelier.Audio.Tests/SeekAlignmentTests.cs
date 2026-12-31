using NAudio.Wave;
using FruitsAtelier.App.Audio;

internal static class SeekAlignmentTests
{
    public static async Task VorbisTail(string file)
    {
        PausePositionTests.BufferedPlayer player = null!;
        using var audio = new AudioTransport(1, () => player = new());
        if (!await audio.LoadAsync(file)) throw new Exception(audio.Error);
        double target = audio.DurationMs - 150;
        audio.Seek(target);
        await audio.WaitForCommandsAsync();
        double position = audio.PositionMs;
        int rate = player.OutputWaveFormat.SampleRate;
        long frame = (long)Math.Round(position * rate / 1000);
        if (Math.Abs(frame - Math.Round(target * rate / 1000)) > 1)
            throw new Exception($"OGG seek to {target:R} ms landed at {position:R} ms.");
        audio.Play();
        await audio.WaitForCommandsAsync();

        using var reader = new NAudio.Vorbis.VorbisWaveReader(file);
        var reference = new NAudio.Wave.SampleProviders.SampleToWaveProvider16(reader.ToSampleProvider());
        long skip = frame * reference.WaveFormat.BlockAlign;
        var buffer = new byte[Math.Max(65536, player.FirstBuffer.Length)];
        while (skip > 0)
        {
            int read = reference.Read(buffer, 0, (int)Math.Min(skip, buffer.Length));
            if (read == 0) throw new EndOfStreamException();
            skip -= read;
        }
        int count = reference.Read(buffer, 0, player.FirstBuffer.Length);
        if (!player.FirstBuffer.AsSpan().SequenceEqual(buffer.AsSpan(0, count)))
            throw new Exception("OGG playback after a seek into the last page differs from continuous waveform decoding.");
    }

    public static Task Run(string root)
    {
        var failures = new List<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(root, "artifacts", "beatmaps"), "*.mp3", SearchOption.AllDirectories).Take(2))
        {
            byte[] baseline;
            using (var sequential = MediaFoundationAudioReader.Open(file, allowParallel: false))
            {
                baseline = new byte[sequential.Length];
                sequential.ReadExactly(baseline, 0, baseline.Length);
            }
            using var seeking = MediaFoundationAudioReader.Open(file);
            if (seeking.Length != baseline.Length) throw new Exception("MP3 duration differs from continuous decode.");
            var buffer = new byte[65536];
            for (int offset = 0; offset < baseline.Length; offset += buffer.Length)
            {
                int size = Math.Min(buffer.Length, baseline.Length - offset);
                seeking.ReadExactly(buffer, 0, size);
                if (!buffer.AsSpan(0, size).SequenceEqual(baseline.AsSpan(offset, size)))
                    throw new Exception($"{Path.GetFileName(file)} differs from continuous decode in the block at byte {offset}.");
            }
            int alignment = seeking.WaveFormat.BlockAlign;
            int bytesPerSecond = seeking.WaveFormat.AverageBytesPerSecond;
            foreach (double targetMs in new[] { 12345.0, 200.0, 17123.0, seeking.TotalTime.TotalMilliseconds / 2,
                1100.0, seeking.TotalTime.TotalMilliseconds - 100, seeking.TotalTime.TotalMilliseconds, 0.0 })
            {
                long desired = (long)(targetMs * bytesPerSecond / 1000);
                desired -= desired % alignment;
                seeking.Position = desired;
                if (seeking.Position != desired) throw new Exception("Paused seek did not preserve the exact PCM frame index.");
                byte[] actual = new byte[bytesPerSecond / 4 / alignment * alignment];
                int count = seeking.Read(actual, 0, actual.Length);
                bool same = count == Math.Min(actual.Length, baseline.Length - desired)
                    && baseline.AsSpan((int)desired, count).SequenceEqual(actual.AsSpan(0, count));
                if (!same)
                {
                    var lag = FindLag(baseline, actual, (int)desired, seeking.WaveFormat, 0);
                    string diagnosis = $"{Path.GetFileName(file)} seek {targetMs:0.###}ms: sample mismatch, best correlation offset {lag.OffsetMs:0.###}ms (r={lag.Score:0.000})";
                    Console.WriteLine("  " + diagnosis);
                    failures.Add(diagnosis);
                }
            }
        }
        if (failures.Count > 0) throw new Exception(string.Join(Environment.NewLine, failures));
        return Task.CompletedTask;
    }

    private static (double OffsetMs, double Score) FindLag(byte[] reference, byte[] actual, int position, WaveFormat format, int skip)
    {
        int align = format.BlockAlign;
        int range = format.SampleRate;
        int step = Math.Max(1, format.SampleRate / 1000);
        int best = 0;
        double bestScore = double.NegativeInfinity;
        for (int lag = -range; lag <= range; lag += step) Consider(lag);
        int coarse = best;
        for (int lag = coarse - step; lag <= coarse + step; lag++) Consider(lag);
        return (best * 1000.0 / format.SampleRate, bestScore);

        void Consider(int lag)
        {
            if (position + lag * align + skip < 0 || position + lag * align + actual.Length > reference.Length) return;
            double cross = 0, aEnergy = 0, bEnergy = 0;
            for (int offset = skip; offset < actual.Length; offset += align * 13)
            {
                short a = BitConverter.ToInt16(actual, offset);
                short b = BitConverter.ToInt16(reference, position + lag * align + offset);
                cross += (double)a * b; aEnergy += (double)a * a; bEnergy += (double)b * b;
            }
            double score = cross / Math.Sqrt(Math.Max(1, aEnergy * bEnergy));
            if (score > bestScore) { bestScore = score; best = lag; }
        }
    }
}
