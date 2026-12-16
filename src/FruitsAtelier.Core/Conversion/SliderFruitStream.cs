using System.Globalization;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Core;

public static class SliderFruitStream
{
    public const int MaximumObjects = LegacyCatchRules.MaximumNestedObjects;
    public static IReadOnlyList<ConvertedCatchObject> Convert(MapDocument document, CurveTrack track)
        => Convert(document, track, new TimingMap.Lookup(document));

    public static IReadOnlyList<ConvertedCatchObject> Convert(MapDocument document, CurveTrack track, TimingMap.Lookup timing)
    {
        var samples = Sampling(track, timing);
        var result = new List<ConvertedCatchObject>();
        for (int index = 0; index <= samples.Last; index++)
        {
            double time = samples.Time(index);
            double target = CurveMath.PositionAtTime(track, time);
            if (track.Stack is { } stack)
            {
                double progress = samples.End > samples.Start ? (time - samples.Start) / (samples.End - samples.Start) : 0;
                target += ((index % 2 == 0) == stack.StartLeft ? -1 : 1) * stack.DistanceAt(progress);
                target = Math.Clamp(target, 0, 512) + stack.AdjustmentAt(progress);
            }
            target = Math.Clamp(target, 0, 512);
            float x = (float)target;
            result.Add(new(track.Id, index, CatchObjectKind.Fruit, time, x, target, x, 0, true));
        }
        return result;
    }

    internal readonly record struct Samples(double Start, double End, double BeatLength, int Divisor, int Last)
    {
        internal double Time(int index) => Math.Min(End, Start + index * BeatLength / Divisor);
    }

    internal static Samples Sampling(CurveTrack track, TimingMap.Lookup timing)
    {
        if (track.StreamSnapDivisor is not (>= 1 and <= 16 or 24 or 32 or 48))
            throw new CatchConversionException(L.Get("stream.invalidSnap"));
        if (track.Stack is { IsValid: false }) throw new CatchConversionException(L.Get("stack.invalid"));
        double start = track.Nodes[0].TimeMs, end = CurveMath.EndTimeMs(track);
        double beatLength = timing.At(start).BeatLengthMs;
        double step = beatLength / track.StreamSnapDivisor.Value;
        double intervals = (end - start) / step;
        if (!double.IsFinite(intervals) || intervals < 0 || intervals >= LegacyCatchRules.MaximumNestedObjects)
            throw new CatchConversionException(L.Get("stream.tooMany"));
        return new(start, end, beatLength, track.StreamSnapDivisor.Value, (int)Math.Floor(intervals + 1e-8));
    }

    public static bool IsNewCombo(CurveTrack track, int index, double timeMs)
    {
        if (index > 0) return track.StreamNewComboOffsets.Any(offset => Math.Abs(timeMs - track.Nodes[0].TimeMs - offset) < 1e-7);
        string[] fields = track.OriginalLine?.Split(',') ?? [];
        return fields.Length > 3 && int.TryParse(fields[3], out int flags) && (flags & 4) != 0;
    }

    // Stream fruits inherit object samples; additional combo starts follow their time offset from the head.
    public static string FruitLine(CurveTrack track, int index, string x, string time, HitSampleSettings? copiedSample = null, double? timeMs = null)
    {
        string[] source = track.OriginalLine?.Split(',') ?? [];
        int flags = source.Length > 3 && int.TryParse(source[3], out int value) ? value : 0;
        string sound = source.Length > 4 ? source[4] : "0";
        string sample = source.Length > 10 ? source[10] : "0:0:0:0:";
        if (copiedSample is not null)
        { sound = copiedSample.Additions.ToString(CultureInfo.InvariantCulture); sample = HitsoundCopier.SampleText(copiedSample); }
        int type = 1 | (index == 0 ? flags & (4 | 112) : 0);
        if (index > 0 && timeMs is { } at && IsNewCombo(track, index, at)) type |= 4;
        return $"{x},192,{time},{type.ToString(CultureInfo.InvariantCulture)},{sound},{sample}";
    }
}
