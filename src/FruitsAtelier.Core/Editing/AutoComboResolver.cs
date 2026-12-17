namespace FruitsAtelier.Core;

public readonly record struct ComboTarget(Guid Id, double OffsetMs);

public sealed class AutoComboState
{
    public bool Enabled { get; set; }
    // Zero follows the meter of each red point.
    public double Beats { get; set; }
    public int Measures { get; set; } = 1;
    public bool JoinNext { get; set; }
    public HashSet<Guid> Managed { get; private set; } = [];
    public HashSet<ComboTarget> Manual { get; private set; } = [];
    public HashSet<double> Suppressed { get; private set; } = [];

    public bool Automatic(Guid id, double offset = 0) => Managed.Contains(id) && !Manual.Contains(Target(id, offset));
    public static ComboTarget Target(Guid id, double offset) => new(id, Math.Round(offset, 6));

    internal AutoComboState DeepClone() => new()
    {
        Enabled = Enabled, Beats = Beats, Measures = Measures, JoinNext = JoinNext,
        Managed = new(Managed), Manual = new(Manual), Suppressed = new(Suppressed)
    };

    internal static bool Equal(AutoComboState? a, AutoComboState? b) => a == b || a is not null && b is not null
        && a.Enabled == b.Enabled && a.Beats == b.Beats && a.Measures == b.Measures && a.JoinNext == b.JoinNext
        && a.Managed.SetEquals(b.Managed) && a.Manual.SetEquals(b.Manual) && a.Suppressed.SetEquals(b.Suppressed);
}

public sealed class AutoComboResolver
{
    private readonly record struct Entry(Guid Id, double Start, double End, int Order, int Index,
        double Offset, bool Flag, bool Banana, int Sequence);
    private readonly List<Entry> entries;
    private readonly TimingMap.Lookup timing;
    private readonly AutoComboState state;
    private readonly HashSet<double> suppressed = [];

    public AutoComboResolver(MapDocument map, CatchConversionResult conversion)
        : this(map, null, map.AutoCombo?.JoinNext != true ? null : conversion.Sliders.ToDictionary(s => s.SourceId, s => s.StartTimeMs + s.DurationMs)) { }

    private AutoComboResolver(MapDocument map, ImportedSliderLengthCache? lengths, Dictionary<Guid, double>? ends, AutoComboState? draft = null)
    {
        state = draft ?? map.AutoCombo ?? throw new ArgumentException(nameof(map));
        timing = new(map);
        entries = new(map.Fruits.Count + map.Tracks.Count + map.ImportedSliders.Count + map.BananaShowers.Count);
        foreach (var f in map.Fruits) Add(f.Id, f.TimeMs, f.TimeMs, f.SourceOrder, f.OriginalLine);
        foreach (var t in map.Tracks)
        {
            if (t.Nodes.Count < 2) continue;
            double start = t.Nodes[0].TimeMs, end = CurveMath.EndTimeMs(t);
            if (t.StreamSnapDivisor is null) Add(t.Id, start, end, t.SourceOrder, t.OriginalLine);
            else
            {
                Add(t.Id, start, start, t.SourceOrder, t.OriginalLine);
                SliderFruitStream.Samples samples;
                // Incomplete patterns keep their head until conversion can sample the stream again.
                try { samples = SliderFruitStream.Sampling(t, timing); }
                catch (CatchConversionException) { continue; }
                for (int i = 1; i <= samples.Last; i++)
                {
                    double time = samples.Time(i);
                    entries.Add(new(t.Id, time, time, t.SourceOrder, i, time - start,
                        SliderFruitStream.IsNewCombo(t, i, time), false, entries.Count));
                }
            }
        }
        foreach (var s in map.ImportedSliders)
        {
            double end = !state.JoinNext ? s.TimeMs : ends is null ? lengths!.EndTimeMs(map, s, timing) : ends.GetValueOrDefault(s.Id, s.TimeMs);
            Add(s.Id, s.TimeMs, end, s.SourceOrder, s.OriginalLine);
        }
        foreach (var b in map.BananaShowers) entries.Add(new(b.Id, b.TimeMs, b.EndTimeMs, b.SourceOrder, 0, 0, false, true, entries.Count));
        entries.Sort(static (a, b) =>
        {
            int time = a.Start.CompareTo(b.Start);
            if (time != 0) return time;
            int order = a.Order.CompareTo(b.Order);
            if (order != 0) return order;
            // Stream fruits use the parent start as the next tie breaker on the object timeline.
            int parent = b.Offset.CompareTo(a.Offset);
            return parent != 0 ? parent : a.Sequence.CompareTo(b.Sequence);
        });
        if (draft is null)
            foreach (double time in state.Suppressed) suppressed.Add(Bucket(time));

        void Add(Guid id, double start, double end, int order, string? line)
            => entries.Add(new(id, start, end, order, 0, 0, ObjectFlags.HasNewCombo(line), false, entries.Count));
    }

    // Use the authoring grid. A tail exactly on the next boundary belongs to the preceding interval.
    private double Bucket(double time, bool tail = false)
    {
        var red = timing.RedTimes;
        int i = Array.BinarySearch(red, time);
        if (i < 0) i = ~i;
        if (i < red.Length && red[i] - time <= 2) time = red[i];
        else if (i > 0 && time - red[i - 1] <= 2) time = red[i - 1];
        var at = timing.At(tail ? Math.BitDecrement(time) : time);
        double step = at.BeatLengthMs * (state.Beats == 0 ? (double)at.Meter * state.Measures : state.Beats);
        double position = (time - at.OffsetMs) / step;
        double nearest = Math.Round(position);
        double index = Math.Abs(time - (at.OffsetMs + nearest * step)) <= 2 + 1e-7 ? nearest - (tail ? 1 : 0) : Math.Floor(position);
        return at.OffsetMs + index * step;
    }

    private double Group(Entry e) => state.JoinNext && !e.Banana && e.End > e.Start
        ? Math.Max(Bucket(e.Start), Bucket(e.End, true)) : Bucket(e.Start);

    public static (AutoComboState State, int Added, int Removed) PlanSelection(MapDocument map,
        IReadOnlySet<Guid> ids, bool preserveManual, double beats, bool joinNext, CatchConversionResult conversion, int measures = 1)
    {
        var state = map.AutoCombo?.DeepClone() ?? new();
        state.Enabled = true; state.Beats = beats; state.Measures = measures; state.JoinNext = joinNext;
        var resolver = new AutoComboResolver(map, null, joinNext
            ? conversion.Sliders.ToDictionary(s => s.SourceId, s => s.StartTimeMs + s.DurationMs) : null, state);
        var selected = new HashSet<double>();
        if (preserveManual)
            foreach (var track in map.Tracks.Where(t => ids.Contains(t.Id) && !state.Managed.Contains(t.Id)))
                foreach (double offset in track.StreamNewComboOffsets)
                    state.Manual.Add(AutoComboState.Target(track.Id, offset));
        foreach (var e in resolver.entries)
        {
            if (!ids.Contains(e.Id) || e.Banana) continue;
            if (preserveManual && e.Index == 0 && e.Flag && !state.Managed.Contains(e.Id))
                state.Manual.Add(AutoComboState.Target(e.Id, e.Offset));
            selected.Add(resolver.Group(e));
        }
        if (!preserveManual)
        {
            state.Manual.RemoveWhere(t => ids.Contains(t.Id));
            state.Suppressed.RemoveWhere(time => selected.Contains(resolver.Bucket(time)));
        }
        foreach (var e in resolver.entries)
            if (ids.Contains(e.Id) && !e.Banana) state.Managed.Add(e.Id);
        foreach (double time in state.Suppressed) resolver.suppressed.Add(resolver.Bucket(time));
        var delta = resolver.Resolve(null);
        return (state, delta.Added, delta.Removed);
    }

    internal static bool Reconcile(MapDocument before, MapDocument map, ImportedSliderLengthCache lengths)
    {
        if (map.AutoCombo is not { } state || !state.Enabled && state.Managed.Count == 0 && state.Manual.Count == 0) return false;
        bool changed = false;
        var present = ParentIds(map);
        if (state.Enabled)
        {
            var existing = ParentIds(before);
            var resolver = new AutoComboResolver(map, lengths, null);
            foreach (var e in resolver.entries)
            {
                if (e.Banana || existing.Contains(e.Id) || state.Managed.Contains(e.Id)) continue;
                if (e.Flag) state.Manual.Add(AutoComboState.Target(e.Id, e.Offset));
            }
            foreach (var id in present)
                if (!existing.Contains(id)) state.Managed.Add(id);
            if (before.AutoCombo is { } old && old.Manual.Any(t => !present.Contains(t.Id)))
            {
                var prior = new AutoComboResolver(before, lengths, null);
                foreach (var e in prior.entries)
                    if (!present.Contains(e.Id) && e.Flag && old.Manual.Contains(AutoComboState.Target(e.Id, e.Offset)))
                    {
                        double group = prior.Group(e);
                        if (resolver.entries.Any(current => current.Start == e.Start && current.Flag
                            && state.Manual.Contains(AutoComboState.Target(current.Id, current.Offset)))) continue;
                        state.Suppressed.Add(group);
                        resolver.suppressed.Add(resolver.Bucket(group));
                    }
            }
            changed = resolver.Resolve(map) != (0, 0);
        }
        state.Managed.IntersectWith(present);
        state.Manual.RemoveWhere(t => !present.Contains(t.Id));
        return changed;

        static HashSet<Guid> ParentIds(MapDocument d) => d.Fruits.Select(f => f.Id).Concat(d.Tracks.Select(t => t.Id))
            .Concat(d.ImportedSliders.Select(s => s.Id)).ToHashSet();
    }

    private (int Added, int Removed) Resolve(MapDocument? map)
    {
        int added = 0, removed = 0;
        for (int i = 0; i < entries.Count;)
        {
            if (entries[i].Banana) { i++; continue; }
            double group = Group(entries[i]);
            bool start = i > 0 && !entries[i - 1].Banana && !suppressed.Contains(group);
            int end = i;
            do
            {
                var e = entries[end];
                if (!state.Managed.Contains(e.Id) || (end == i || e.Flag) && !state.Automatic(e.Id, e.Offset))
                    start = false;
                end++;
            } while (end < entries.Count && !entries[end].Banana && Group(entries[end]) <= group);
            for (int j = i; j < end; j++)
            {
                var e = entries[j];
                bool desired = start && j == i;
                if (desired == e.Flag || !state.Automatic(e.Id, e.Offset)) continue;
                if (desired) added++; else removed++;
                if (map is not null) ObjectFlags.SetStreamNewCombo(map, e.Id, e.Index, e.Start, desired);
            }
            i = end;
        }
        return (added, removed);
    }

    public bool Preview(double start, double end, bool replace)
    {
        double group = state.JoinNext && end > start ? Math.Max(Bucket(start), Bucket(end, true)) : Bucket(start);
        if (suppressed.Contains(group)) return false;
        int low = 0, high = entries.Count;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (entries[mid].Start <= start) low = mid + 1;
            else high = mid;
        }
        int previous = low - 1;
        while (previous >= 0 && replace && Math.Abs(start - entries[previous].Start) <= 2 && entries[previous].Index == 0) previous--;
        if (previous < 0 || entries[previous].Banana || Group(entries[previous]) >= group) return false;
        for (int i = low; i < entries.Count && !entries[i].Banana && Group(entries[i]) <= group; i++)
        {
            var e = entries[i];
            if (replace && e.Start - start <= 2 && e.Index == 0) continue;
            if (!state.Managed.Contains(e.Id) || e.Flag && !state.Automatic(e.Id, e.Offset)) return false;
        }
        return true;
    }
}
