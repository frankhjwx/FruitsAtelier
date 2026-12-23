using L = FruitsAtelier.Localization.Strings;
// Portions adapted from osu!lazer, Copyright (c) ppy Pty Ltd <contact@ppy.sh>.
// Licensed under the MIT Licence; see LICENCE.osu.txt and UPSTREAM.md in this directory.
namespace FruitsAtelier.Core;

internal struct CatchLegacyRandom
{
    private uint x;
    private uint y;
    private uint z;
    private uint w;
    internal readonly uint LastUInt => w;

    public CatchLegacyRandom(int seed)
    {
        x = (uint)seed;
        y = 842502087;
        z = 3579807591;
        w = 273326509;
    }

    internal readonly bool SameState(CatchLegacyRandom other) => x == other.x && y == other.y && z == other.z && w == other.w;

    public int Next()
    {
        uint t = x ^ (x << 11);
        x = y;
        y = z;
        z = w;
        w = w ^ (w >> 19) ^ t ^ (t >> 8);
        return (int)(w & 0x7fffffff);
    }

    public int NextTinyOffset() => (int)(-20 + Next() * (1.0 / 2147483648.0) * 40);
    public double NextDouble() => Next() * (1.0 / 2147483648.0);
}

internal enum SliderEventKind { Head, Tick, LegacyLastTick, Tail, Repeat }
internal readonly record struct SliderEvent(SliderEventKind Kind, double TimeMs, double Progress);
internal sealed record NestedCatchEvent(CatchObjectKind Kind, double TimeMs, double Progress)
{
    public int RawOffset { get; set; }
}

internal static class LegacyCatchRules
{
    internal const double MinimumSliderVelocityMultiplier = 0.1;
    internal const double MaximumSliderVelocityMultiplier = 10;
    internal const double MaximumPathLength = 100_000;
    internal const int MaximumNestedObjects = 50_000;

    public static double Velocity(double beatLength, double sliderMultiplier, double sv)
    {
        double inheritedBeatLengthMagnitude = Math.Clamp((float)(100 / sv),
            (float)(100 / MaximumSliderVelocityMultiplier), (float)(100 / MinimumSliderVelocityMultiplier));
        return 100 * sliderMultiplier / (beatLength * (inheritedBeatLengthMagnitude / 100));
    }

    internal static double TickDistance(MapDocument document, double velocity, double beatLength, double sv)
    {
        // Before v8, inherited SV changes tick frequency as well as slider speed.
        double multiplier = document.LegacySliderTicks ? 1 / sv : 1;
        return velocity * beatLength / document.SliderTickRate * multiplier;
    }

    internal static double CompensatedSv(MapDocument document, double sourceBase, double sourceSv, double beatLength,
        double start, int spans, double spanLengthOrDuration, bool generated)
    {
        double ratio = sourceBase / document.EffectiveSliderMultiplier;
        double sourceMagnitude = Math.Clamp((float)(100 / sourceSv), 10, 1000);
        double scaled = sourceMagnitude / ratio;
        float magnitude = (float)SliderMultiplierEditing.ScaleBeatLength(sourceMagnitude, ratio, requireRepresentable: false);
        if (magnitude == scaled || scaled is < 10 or > 1000) return 100d / magnitude;

        // Stable rounds travelled distance to float before truncating tick times. A one-ms
        // shift also changes the tiny samples used to build an FSlider's entire path.
        double originalVelocity = Velocity(beatLength, sourceBase, sourceSv);
        double originalSpan = generated ? spanLengthOrDuration : spanLengthOrDuration / originalVelocity;
        double length = generated ? originalSpan * originalVelocity : spanLengthOrDuration;
        if (!double.IsFinite(originalSpan) || !double.IsFinite(length) || generated && length > MaximumPathLength)
            return 100d / magnitude;
        double originalSaved = generated && spans > 1 ? OsuBeatmapWriter.QuantizeBeatLength(length) / originalVelocity : originalSpan;
        start = OsuBeatmapWriter.QuantizeTime(start);
        var expected = CreateNested(start, originalSpan, originalVelocity,
            TickDistance(document, originalVelocity, beatLength, sourceSv), length, spans, legacyImported: !generated);
        if (Matches(magnitude)) return 100d / magnitude;
        float lower = magnitude, upper = magnitude;
        // Bound retries for dense or unusually long sliders.
        int steps = Math.Min(64, MaximumNestedObjects / expected.Count);
        for (int step = 0; step < steps; step++)
        {
            lower = MathF.BitDecrement(lower);
            if (lower >= 10 && Matches(lower)) return 100d / lower;
            upper = MathF.BitIncrement(upper);
            if (upper <= 1000 && Matches(upper)) return 100d / upper;
        }
        return 100d / magnitude;

        bool Matches(float candidate)
        {
            double sv = 100d / candidate;
            double velocity = Velocity(beatLength, document.EffectiveSliderMultiplier, sv);
            // Imported paths keep their length. Authored paths keep their span duration.
            double distance = generated ? originalSpan * velocity : length;
            double span = generated ? originalSpan : distance / velocity;
            if (generated && distance > MaximumPathLength || Math.Abs(span - originalSpan) * spans >= .001) return false;
            if (generated && spans > 1)
            {
                // Saving the length at 15 significant digits can move a repeat just below an integer.
                double saved = OsuBeatmapWriter.QuantizeBeatLength(distance) / velocity;
                for (int i = 1; i < spans; i++)
                    if ((int)(start + originalSaved * i) != (int)(start + saved * i)) return false;
            }
            var actual = CreateNested(start, span, velocity, TickDistance(document, velocity, beatLength, sv),
                distance, spans, legacyImported: !generated);
            if (actual.Count != expected.Count) return false;
            for (int i = 0; i < actual.Count; i++)
                if (actual[i].Kind != expected[i].Kind || Math.Abs(actual[i].TimeMs - expected[i].TimeMs) >= .001) return false;
            return true;
        }
    }

    public static List<NestedCatchEvent> CreateNested(double start, double duration, double velocity, double tickDistance, double length, int spanCount = 1,
        bool quantizeStart = false, bool legacyImported = false)
    {
        if (!legacyImported && length > MaximumPathLength)
            throw new CatchConversionException(L.Get("core.legacyRules.lengthLimit"));
        var nested = new List<NestedCatchEvent>();
        SliderEvent? previous = null;
        // Export truncates slider heads. Count tiny intervals at that origin, then
        // restore authored time so curve targets and editing retain sub-millisecond precision.
        double eventStart = quantizeStart ? OsuBeatmapWriter.QuantizeTime(start) : start;
        double timeOffset = start - eventStart;
        foreach (var current in Events(eventStart, duration, velocity, tickDistance, length, spanCount))
        {
            if (previous is SliderEvent last)
            {
                double interval = (int)current.TimeMs - (int)last.TimeMs;
                if (interval > 80)
                {
                    float spacing = (float)interval;
                    while (spacing > 100) spacing /= 2;
                    for (float time = (int)last.TimeMs + spacing; time < (int)current.TimeMs;)
                    {
                        double tinyTime = (int)time;
                        Add(CatchObjectKind.TinyDroplet, tinyTime, ProgressAt(tinyTime));
                        float next = time + spacing;
                        if (next <= time) throw new CatchConversionException(L.Get("core.legacyRules.objectLimit"));
                        time = next;
                    }
                }
            }

            // LegacyLastTick does not create a fruit, but remains the origin for the last tiny interval.
            previous = current;
            if (current.Kind == SliderEventKind.Tick)
                Add(CatchObjectKind.Droplet, current.TimeMs, current.Progress);
            else if (current.Kind is SliderEventKind.Head or SliderEventKind.Tail or SliderEventKind.Repeat)
                Add(CatchObjectKind.Fruit, current.TimeMs, current.Progress);
        }
        return nested;

        void Add(CatchObjectKind kind, double time, double progress)
        {
            if (nested.Count >= MaximumNestedObjects)
                throw new CatchConversionException(L.Get("core.legacyRules.objectLimit"));
            nested.Add(new(kind, time + timeOffset, progress));
        }

        double ProgressAt(double time)
        {
            if (duration <= 0) return 0;
            double position = Math.Clamp((time - eventStart) / duration, 0, spanCount);
            int span = Math.Min(spanCount - 1, (int)position);
            double progress = position - span;
            return span % 2 == 0 ? progress : 1 - progress;
        }
    }

    public static void ApplyRandomSequence(List<NestedCatchEvent> nested, ref CatchLegacyRandom rng)
    {
        foreach (var item in nested)
        {
            if (item.Kind == CatchObjectKind.TinyDroplet) item.RawOffset = rng.NextTinyOffset();
            else if (item.Kind == CatchObjectKind.Droplet) rng.Next();
        }
    }

    private static IEnumerable<SliderEvent> Events(double start, double duration, double velocity, double tickDistance, double length, int spanCount)
    {
        double spanLength = length;
        // Legacy tick progress uses the capped distance while span timing retains the full path duration.
        length = Math.Min(MaximumPathLength, length);
        tickDistance = Math.Clamp(tickDistance, 0, length);
        yield return new(SliderEventKind.Head, start, 0);
        var tickProgress = new List<double>();
        if (tickDistance > 0)
        {
            int ticks = 0;
            for (double distance = tickDistance; distance <= length; distance += tickDistance)
            {
                if (distance >= length - velocity * 10) break;
                if (++ticks > MaximumNestedObjects) throw new CatchConversionException(L.Get("core.legacyRules.tickLimit"));
                tickProgress.Add(distance / length);
            }
        }
        for (int span = 0; span < spanCount; span++)
        {
            double spanStart = start + span * duration;
            bool reversed = span % 2 == 1;
            for (int tick = 0; tick < tickProgress.Count; tick++)
            {
                double progress = tickProgress[reversed ? tickProgress.Count - 1 - tick : tick];
                // Stable converts the travelled distance to float before truncating its time.
                // A 200 ms tick gap can consequently become 201 ms and contain three tiny droplets.
                double distance = span * spanLength + (reversed ? 1 - progress : progress) * spanLength;
                double time = (int)(start + (float)distance / (velocity * 1000) * 1000);
                double timedProgress = duration <= 0 ? 0 : Math.Clamp((time - spanStart) / duration, 0, 1);
                yield return new(SliderEventKind.Tick, time, reversed ? 1 - timedProgress : timedProgress);
            }
            if (span < spanCount - 1) yield return new(SliderEventKind.Repeat, spanStart + duration, (span + 1) % 2);
        }
        double finalStart = start + (spanCount - 1) * duration;
        double totalDuration = duration * spanCount;
        double stableEnd = (int)(start + (float)(spanLength * spanCount) / (velocity * 1000) * 1000);
        double lastTickTime = Math.Max((int)start + (int)totalDuration / 2, stableEnd - 36);
        double lastProgress = duration == 0 ? 0 : (lastTickTime - finalStart) / duration;
        yield return new(SliderEventKind.LegacyLastTick, lastTickTime, spanCount % 2 == 0 ? 1 - lastProgress : lastProgress);
        yield return new(SliderEventKind.Tail, start + totalDuration, spanCount % 2);
    }
}

internal class CatchConversionException(string message) : Exception(message);
