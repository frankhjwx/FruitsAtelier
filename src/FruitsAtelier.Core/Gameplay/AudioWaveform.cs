namespace FruitsAtelier.Core;

/// <summary>Multiresolution peak envelope, independent of the playback device.</summary>
public sealed class AudioWaveform
{
    private readonly List<(float Min, float Max)[]> levels = [];
    public double BinMs { get; }
    public double DurationMs => levels[0].Length * BinMs;
    public AudioWaveform(float[] peaks, double binMs)
        : this(Array.ConvertAll(peaks, peak => (-peak, peak)), binMs) { }

    private AudioWaveform((float Min, float Max)[] peaks, double binMs)
    {
        BinMs = binMs;
        levels.Add(peaks);
        while (peaks.Length > 1)
        {
            var next = new (float Min, float Max)[(peaks.Length + 1) / 2];
            for (int i = 0; i < next.Length; i++) next[i] = Merge(peaks[i * 2], peaks[Math.Min(i * 2 + 1, peaks.Length - 1)]);
            levels.Add(next); peaks = next;
        }
    }

    private static (float Min, float Max) Merge((float Min, float Max) a, (float Min, float Max) b)
        => (Math.Min(a.Min, b.Min), Math.Max(a.Max, b.Max));

    public float Peak(double startMs, double endMs)
    {
        if (endMs <= 0 || startMs >= DurationMs) return 0;
        var range = BinRange((int)Math.Floor(startMs / BinMs), (int)Math.Ceiling(endMs / BinMs));
        return Math.Max(-range.Min, range.Max);
    }

    public (float Min, float Max) BinRange(int start, int end)
    {
        start = Math.Max(0, start);
        end = Math.Min(levels[0].Length, end);
        if (start >= end) return default;
        (float Min, float Max) range = (1, -1);
        for (int level = 0; start < end; level++, start /= 2, end /= 2)
        {
            if ((start & 1) != 0) range = Merge(range, levels[level][start++]);
            if ((end & 1) != 0) range = Merge(range, levels[level][--end]);
        }
        return range;
    }

    public static AudioWaveform Read(int sampleRate, int channels, Func<float[], int> read, CancellationToken token)
    {
        if (sampleRate <= 0 || channels is < 1 or > 32) throw new InvalidDataException("Invalid audio format.");
        int framesPerBin = Math.Max(1, sampleRate / 4000), samplesPerBin = framesPerBin * channels;
        var peaks = new List<(float Min, float Max)>(); var buffer = new float[4096 * channels];
        int inBin = 0, count;
        float min = 1, max = -1;
        while ((count = read(buffer)) > 0)
        {
            token.ThrowIfCancellationRequested();
            for (int i = 0; i < count; i++)
            {
                float sample = float.IsFinite(buffer[i]) ? Math.Clamp(buffer[i], -1, 1) : 0;
                min = Math.Min(min, sample);
                max = Math.Max(max, sample);
                if (++inBin != samplesPerBin) continue;
                if ((long)peaks.Count * framesPerBin >= 3600L * sampleRate) throw new InvalidDataException("Audio waveform exceeds one hour.");
                peaks.Add((min, max)); min = 1; max = -1; inBin = 0;
            }
        }
        if (inBin > 0) peaks.Add((min, max));
        return new(peaks.ToArray(), framesPerBin * 1000d / sampleRate);
    }
}
