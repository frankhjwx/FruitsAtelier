// Adapted from ppy/osu 48c4800e3ae4ee752452cdff83bd3787ccf3105f,
// osu.Game.Rulesets.Catch/Replays/CatchAutoGenerator.cs.
// Copyright (c) ppy Pty Ltd. MIT Licence; see LICENSE.osu.txt.
namespace FruitsAtelier.Core;

public readonly record struct CatchAutoFrame(double TimeMs, double X, bool Dashing);
public readonly record struct CatchHyperInterval(double Start, double End);

public sealed partial class CatchAutoPreview
{
    private readonly CatchAutoFrame[] frames;
    private readonly bool[] facingLeft;
    private readonly CatchHyperInterval[] hyperIntervals;
    private readonly (double Time, double From, double To)[] tintChanges;
    private readonly bool lazerEditor;
    public CatchAutoPreview(IReadOnlyList<ConvertedCatchObject> objects, double circleSize,
        IReadOnlyList<ConvertedCatchObject>? parentTraversal = null, bool lazerEditor = false)
    {
        this.lazerEditor = lazerEditor;
        List<CatchAutoFrame> result = lazerEditor ? [] : [new(0, 256, false)];
        var states = HyperDashCalculator.Calculate(objects, circleSize);
        var hyper = new HashSet<(Guid SourceId, int EventIndex)>();
        var intervals = new List<CatchHyperInterval>();
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i].IsHyperDash) hyper.Add((objects[i].SourceId, objects[i].EventIndex));
            if (states[i].TargetIndex is not int target || objects[target].TimeMs <= objects[i].TimeMs) continue;
            var interval = new CatchHyperInterval(objects[i].TimeMs, objects[target].TimeMs);
            if (intervals.Count > 0 && interval.Start <= intervals[^1].End)
                intervals[^1] = intervals[^1] with { End = Math.Max(interval.End, intervals[^1].End) };
            else intervals.Add(interval);
        }
        hyperIntervals = intervals.ToArray();
        var changes = new List<(double Time, double From, double To)>();
        foreach (var interval in hyperIntervals) { Change(interval.Start, 1); Change(interval.End, 0); }
        tintChanges = changes.ToArray();
        void Change(double at, double to)
        {
            double from = changes.Count == 0 ? 0 : Tint(changes[^1], at);
            changes.Add((at, from, to));
        }
        double position = 256, time = 0, halfWidth = CatchSize.CatchWidth(circleSize) / 2;
        foreach (var item in parentTraversal ?? objects)
        {
            double targetX = lazerEditor ? (float)item.X : item.X;
            double available = item.TimeMs - time;
            if (available < 0) continue;
            double distance = lazerEditor ? Math.Abs((float)targetX - (float)position) : Math.Abs(targetX - position);
            double speed = distance == 0 ? 0 : distance / available;
            if (distance < halfWidth)
            {
                Add(item.TimeMs, position); time = item.TimeMs; continue;
            }
            if (speed > 1) { if (!lazerEditor) Add(time, position, true); Add(item.TimeMs, targetX); }
            else if (hyper.Contains((item.SourceId, item.EventIndex)))
            {
                Add(time, position); Add(item.TimeMs, targetX);
            }
            else if (speed > .5)
            {
                double dashTime = (distance / .5 - available) / 2;
                Add(lazerEditor ? time + 1 : Math.Min(item.TimeMs, time + 1), position, true);
                Add(time + dashTime, lazerEditor
                    ? (float)position + ((float)targetX - (float)position) * (float)(dashTime / available)
                    : position + (targetX - position) * dashTime / available);
                Add(item.TimeMs, targetX);
            }
            else
            {
                Add(item.TimeMs - distance / .5, position); Add(item.TimeMs, targetX);
            }
            position = targetX; time = item.TimeMs;
        }
        if (result.Count == 0) result.Add(new(0, 256, false));
        frames = result.OrderBy(frame => frame.TimeMs).ToArray();
        facingLeft = Facing(frames);
        void Add(double at, double x, bool dash = false) => result.Add(new(at, Math.Clamp(x, 0, 512), dash));
    }
    private static bool[] Facing(CatchAutoFrame[] frames)
    {
        var left = new bool[frames.Length];
        for (int i = 1; i < frames.Length; i++)
            left[i] = frames[i].X == frames[i - 1].X ? left[i - 1] : frames[i].X < frames[i - 1].X;
        return left;
    }
    public bool HyperDashingAt(double time)
    {
        int index = HyperUpperBound(time) - 1;
        return index >= 0 && time < hyperIntervals[index].End;
    }
    public double HyperTintAt(double time)
    {
        int low = 0, high = tintChanges.Length;
        while (low < high) { int mid = low + (high - low) / 2; if (tintChanges[mid].Time <= time) low = mid + 1; else high = mid; }
        int index = low - 1;
        return index < 0 ? 0 : Tint(tintChanges[index], time);
    }
    public IEnumerable<double> HyperStarts(double from, double to)
    {
        int index = HyperUpperBound(from);
        for (; index < hyperIntervals.Length && hyperIntervals[index].Start <= to; index++) yield return hyperIntervals[index].Start;
    }
    private static double Tint((double Time, double From, double To) change, double time)
        => change.To + (change.From - change.To) * Math.Pow(1 - Math.Clamp((time - change.Time) / 180, 0, 1), 5);
    private int HyperUpperBound(double time)
    {
        int low = 0, high = hyperIntervals.Length;
        while (low < high) { int mid = low + (high - low) / 2; if (hyperIntervals[mid].Start <= time) low = mid + 1; else high = mid; }
        return low;
    }
    public CatchAutoFrame At(double time)
    {
        int low = 0, high = frames.Length;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (frames[mid].TimeMs <= time) low = mid + 1; else high = mid;
        }
        if (low == 0) return frames[0];
        var from = frames[low - 1];
        if (low == frames.Length) return from;
        var to = frames[low];
        double progress = (time - from.TimeMs) / (to.TimeMs - from.TimeMs);
        double x = from.X + (to.X - from.X) * progress;
        return new(time, lazerEditor ? (float)x : x, from.Dashing);
    }

    public bool FacingLeftAt(double time)
    {
        int low = 0, high = frames.Length;
        while (low < high) { int mid = low + (high - low) / 2; if (frames[mid].TimeMs <= time) low = mid + 1; else high = mid; }
        int index = low - 1;
        if (index < 0) return false;
        if (index + 1 < frames.Length && time > frames[index].TimeMs && frames[index + 1].X != frames[index].X)
            return frames[index + 1].X < frames[index].X;
        return facingLeft[index];
    }
}
