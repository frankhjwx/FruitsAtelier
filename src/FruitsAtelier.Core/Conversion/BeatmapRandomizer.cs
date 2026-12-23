using System.Buffers.Binary;

namespace FruitsAtelier.Core;

public static class BeatmapRandomizer
{
    // Existing projects retain their settings even when the effect is unavailable.
    public static bool IsAvailable => false;

    // Independent samples keep inserted parents and osu!'s legacy RNG out of the effect sequence.
    public static double Sample(BeatmapRandomizerSettings settings, Guid parent, int index, int attempt = 0)
    {
        Span<byte> bytes = stackalloc byte[16];
        parent.TryWriteBytes(bytes);
        ulong state = BinaryPrimitives.ReadUInt64LittleEndian(bytes) ^ Mix(BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]));
        state = Mix(state ^ (uint)settings.Seed) ^ ((ulong)(uint)index << 32 | (uint)attempt);
        double u = Uniform(state), v = Uniform(state ^ 0x9E3779B97F4A7C15UL);
        return settings.Strength * (settings.Distribution switch
        {
            RandomizerDistribution.Uniform => Math.Sqrt(3) * (2 * u - 1),
            RandomizerDistribution.Laplace => Math.CopySign(-Math.Log(1 - 2 * Math.Abs(u - .5)) / Math.Sqrt(2), u - .5),
            RandomizerDistribution.Binary => u < .5 ? -1d : 1d,
            _ => Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v)
        });

        static double Uniform(ulong value) => ((Mix(value) >> 12) + .5) / (1UL << 52);
        static ulong Mix(ulong value)
        {
            value = unchecked((value ^ value >> 30) * 0xBF58476D1CE4E5B9UL);
            value = unchecked((value ^ value >> 27) * 0x94D049BB133111EBUL);
            return value ^ value >> 31;
        }
    }

    internal static OsuWriteResult Render(MapDocument map, BeatmapRandomizerSettings settings,
        OsuWriteResult baseline, bool compensate, OsuWriteCache? cache)
    {
        var original = baseline.PlayableObjects;
        var input = new RandomizerInput(map, settings, original);
        var events = input.Events;
        var groups = input.Groups;
        var locked = new HashSet<Guid>();
        var reference = settings.PreserveHyperdashes ? HyperDashCalculator.Calculate(original, map.CircleSize) : null;

        // Repeated spans share a single path. If read-back cannot represent a proposed path,
        // freeze only the affected parents and solve the other movements against their original positions.
        for (int pass = 0; pass < 3; pass++)
        {
            var plan = input.Solve(locked, pass == 2, out var changed);
            var copy = map.DeepClone();
            copy.BeatmapRandomizer = null;
            var fruits = copy.Fruits.ToDictionary(f => f.Id);
            var streams = new Dictionary<(Guid, int), double>();
            for (int i = 0; i < events.Length; i++)
            {
                var item = events[i];
                if (plan.X[i] == item.X || groups.ContainsKey(item.SourceId)) continue;
                if (fruits.TryGetValue(item.SourceId, out var fruit)) fruit.X = plan.X[i];
                else streams[(item.SourceId, item.EventIndex)] = plan.X[i];
            }

            if (changed.Count != 0)
                ApplySliders(copy, settings.Sliders, changed, groups, events, plan.X);

            OsuWriteResult result;
            try { result = OsuBeatmapWriter.SerializeAuthored(copy, compensate, cache, streams); }
            catch (InvalidDataException) when (changed.Count > 0)
            {
                var converted = CatchStreamConverter.Convert(copy, compensate, cache?.Source);
                var built = converted.Sliders.Select(s => s.SourceId).ToHashSet();
                int previous = locked.Count;
                foreach (var id in changed)
                    if (!built.Contains(id)) locked.Add(id);
                if (locked.Count == previous) locked.UnionWith(changed);
                continue;
            }
            if (!result.ObjectSequenceMatches || !SameSequence(original, result.PlayableObjects, locked))
            {
                if (changed.Count == 0) break;
                continue;
            }
            if (reference is not null)
            {
                var states = HyperDashCalculator.Calculate(result.PlayableObjects, map.CircleSize);
                bool mismatch = false;
                for (int i = 0; i < states.Length; i++)
                {
                    if (states[i].TargetIndex == reference[i].TargetIndex) continue;
                    mismatch = true;
                    if (changed.Contains(original[i].SourceId)) locked.Add(original[i].SourceId);
                    var next = states[i].TargetIndex ?? reference[i].TargetIndex;
                    if (next.HasValue && changed.Contains(original[next.Value].SourceId)) locked.Add(original[next.Value].SourceId);
                }
                if (mismatch && changed.Count == 0) break;
                if (mismatch) continue;
            }
            result.BeforeRandomization = baseline;
            result.RandomizerConstrained = plan.Constrained;
            return result;
        }

        baseline.RandomizerConstrained = input.TargetCount;
        return baseline;
    }

    // Gesture feedback shares the placement constraints without rebuilding slider geometry or exporting the map.
    public static IReadOnlyList<ConvertedCatchObject> Preview(MapDocument map, BeatmapRandomizerSettings settings,
        IReadOnlyList<ConvertedCatchObject> original)
    {
        if (!settings.Active) return original;
        var input = new RandomizerInput(map, settings, original);
        var plan = input.Solve([], false, out var changed);
        var result = new ConvertedCatchObject[original.Count];
        Dictionary<(Guid, int), double>? tinyOffsets = null;
        foreach (var id in changed)
        {
            var indices = input.Groups[id];
            for (int j = 1; j < indices.Length; j++)
            {
                int a = indices[j - 1], b = indices[j];
                var from = input.Events[a]; var to = input.Events[b];
                for (int k = from.EventIndex + 1; k < to.EventIndex; k++)
                {
                    double weight = (double)(k - from.EventIndex) / (to.EventIndex - from.EventIndex);
                    (tinyOffsets ??= new())[(id, k)] = (1 - weight) * (plan.X[a] - from.X) + weight * (plan.X[b] - to.X);
                }
            }
        }
        int index = 0;
        for (int i = 0; i < original.Count; i++)
        {
            var item = original[i];
            double x = item.Kind switch
            {
                CatchObjectKind.Fruit or CatchObjectKind.Droplet => plan.X[index++],
                CatchObjectKind.TinyDroplet when tinyOffsets is not null
                    => Math.Clamp(item.X + tinyOffsets.GetValueOrDefault((item.SourceId, item.EventIndex)), 0, 512),
                _ => item.X
            };
            result[i] = x == item.X ? item : item with { X = x };
        }
        return result;
    }

    private sealed class RandomizerInput
    {
        private readonly double cs;
        private readonly BeatmapRandomizerSettings settings;
        private readonly HashSet<Guid>? targets;
        public int TargetCount { get; private set; }
        public readonly ConvertedCatchObject[] Events;
        public readonly Dictionary<Guid, int[]> Groups;

        public RandomizerInput(MapDocument map, BeatmapRandomizerSettings settings, IReadOnlyList<ConvertedCatchObject> original)
        {
            this.settings = settings;
            cs = map.CircleSize;
            targets = settings.Targets?.ToHashSet();
            Events = original.Where(o => o.Kind is CatchObjectKind.Fruit or CatchObjectKind.Droplet).ToArray();
            var sliders = map.Tracks.Where(t => t.StreamSnapDivisor is null).Select(t => t.Id)
                .Concat(map.ImportedSliders.Select(t => t.Id)).ToHashSet();
            Groups = Enumerable.Range(0, Events.Length).Where(i => sliders.Contains(Events[i].SourceId))
                .GroupBy(i => Events[i].SourceId).ToDictionary(g => g.Key, g => g.ToArray());
        }

        public PositionPlan Solve(HashSet<Guid> locked, bool freezeSliders, out HashSet<Guid> changed)
        {
            var plan = new PositionPlan(Events, cs, settings);
            changed = [];
            TargetCount = 0;
            for (int i = 0; i < Events.Length; i++)
            {
                var id = Events[i].SourceId;
                if (targets?.Contains(id) == false) continue;
                if (!Groups.TryGetValue(id, out var indices))
                {
                    plan.Move([i], Events[i].EventIndex);
                    TargetCount++;
                    continue;
                }
                if (indices[0] != i || settings.Sliders == RandomizerSliders.Ignore) continue;
                TargetCount += indices.Length;
                if (locked.Contains(id) || freezeSliders)
                {
                    plan.Constrained += indices.Length;
                    continue;
                }
                if (settings.Sliders == RandomizerSliders.Translate) plan.Move(indices, 0);
                else plan.MoveSlider(indices);
                foreach (int j in indices)
                    if (plan.X[j] != Events[j].X) { changed.Add(id); break; }
            }

            return plan;
        }
    }

    private static bool SameSequence(IReadOnlyList<ConvertedCatchObject> before, IReadOnlyList<ConvertedCatchObject> after,
        HashSet<Guid> failed)
    {
        if (before.Count != after.Count) return false;
        bool same = true;
        for (int i = 0; i < before.Count; i++)
        {
            var a = before[i]; var b = after[i];
            if (a.SourceId == b.SourceId && a.EventIndex == b.EventIndex && a.Kind == b.Kind
                && Math.Abs(a.TimeMs - b.TimeMs) < .001) continue;
            failed.Add(a.SourceId);
            failed.Add(b.SourceId);
            same = false;
        }
        return same;
    }

    private static void ApplySliders(MapDocument map, RandomizerSliders mode, HashSet<Guid> changed,
        Dictionary<Guid, int[]> groups, ConvertedCatchObject[] events, double[] positions)
    {
        TimingMap.Lookup? timing = null;
        for (int j = map.ImportedSliders.Count - 1; j >= 0; j--)
        {
            var slider = map.ImportedSliders[j];
            if (!changed.Contains(slider.Id)) continue;
            if (mode == RandomizerSliders.Translate)
            {
                double dx = Offset(slider.Id);
                slider.X += dx;
                for (int i = 0; i < slider.ControlPoints.Count; i++)
                {
                    var point = slider.ControlPoints[i];
                    slider.ControlPoints[i] = point with { X = point.X + dx };
                }
                slider.SyncGeometryLine();
                continue;
            }

            timing ??= new(map);
            var track = new CurveTrack
            {
                Id = slider.Id, OriginalLine = slider.OriginalLine, SourceOrder = slider.SourceOrder,
                SpanCount = slider.SpanCount, BpmMultiplier = slider.BpmMultiplier,
                SliderVelocitySeed = (ImportedSliderConverter.SliderVelocityAt(map, slider, timing), map.EffectiveSliderMultiplier),
                DropletMode = slider.DropletMode ?? (slider.RandomizesDroplets(map)
                    ? SliderDropletMode.Randomize : SliderDropletMode.Derandomize),
                DropletRandomization = slider.RandomizationTrack?.DropletRandomization
            };
            double duration = ImportedSliderConverter.DurationMs(map, slider, timing) / track.SpanCount;
            track.Nodes.Add(new() { TimeMs = slider.TimeMs });
            track.Nodes.Add(new() { TimeMs = slider.TimeMs + duration });
            map.Tracks.Add(track);
            map.ImportedSliders.RemoveAt(j);
        }
        foreach (var track in map.Tracks)
        {
            if (!changed.Contains(track.Id)) continue;
            if (mode == RandomizerSliders.Translate)
            {
                double dx = Offset(track.Id);
                foreach (var node in track.Nodes) node.X += dx;
                continue;
            }
            var indices = groups[track.Id];
            double start = track.Nodes[0].TimeMs, end = track.Nodes[^1].TimeMs;
            track.Kind = CurveKind.Linear;
            track.Nodes.Clear();
            foreach (int i in indices)
            {
                bool tail = i != indices[0] && events[i].Kind == CatchObjectKind.Fruit;
                double time = tail ? end : start + (events[i].TimeMs - events[indices[0]].TimeMs);
                track.Nodes.Add(new() { TimeMs = time, X = positions[i] });
                if (tail) break;
            }
        }
        double Offset(Guid id)
        {
            int i = groups[id][0];
            return positions[i] - events[i].X;
        }
    }

    private sealed class PositionPlan
    {
        private readonly ConvertedCatchObject[] events;
        private readonly BeatmapRandomizerSettings settings;
        private readonly HyperDashContext[] contexts;
        private readonly bool[] hypers;
        public readonly double[] X;
        public int Constrained;

        public PositionPlan(ConvertedCatchObject[] events, double cs, BeatmapRandomizerSettings settings)
        {
            this.events = events;
            this.settings = settings;
            X = events.Select(o => o.X).ToArray();
            contexts = settings.PreserveHyperdashes ? new HyperDashContext[events.Length] : [];
            hypers = settings.PreserveHyperdashes ? new bool[events.Length] : [];
            if (!settings.PreserveHyperdashes || events.Length == 0) return;
            contexts[0] = HyperDashCalculator.CreateContext(cs);
            for (int i = 0; i + 1 < events.Length; i++)
            {
                var pair = Evaluate(i, contexts[i]);
                contexts[i + 1] = pair.NextContext;
                hypers[i] = pair.State.IsHyperDash;
            }
        }

        public void MoveSlider(int[] indices)
        {
            int span = Array.FindIndex(indices, 1, i => events[i].Kind == CatchObjectKind.Fruit);
            if (span < 1) { Constrained += indices.Length; return; }
            var shared = new List<int>[span + 1];
            for (int j = 0; j < indices.Length; j++)
            {
                int offset = j % (2 * span);
                (shared[Math.Min(offset, 2 * span - offset)] ??= []).Add(indices[j]);
            }
            for (int i = 0; i <= span; i++) Move(shared[i].ToArray(), i);
        }

        public void Move(ReadOnlySpan<int> group, int index)
        {
            bool binary = settings.Distribution == RandomizerDistribution.Binary;
            for (int attempt = 0; attempt < (binary ? 2 : 12); attempt++)
            {
                double sample = binary && attempt == 1 ? -Sample(settings, events[group[0]].SourceId, index)
                    : Sample(settings, events[group[0]].SourceId, index, attempt);
                double dx = Math.Round(sample, MidpointRounding.AwayFromZero);
                bool fits = true;
                foreach (int i in group)
                {
                    X[i] = events[i].X + dx;
                    if (X[i] is < 0 or > 512) fits = false;
                }
                if (fits && (!settings.PreserveHyperdashes || Preserves(group[0], group[^1])))
                {
                    if (attempt > 0) Constrained += group.Length;
                    return;
                }
            }
            foreach (int i in group) X[i] = events[i].X;
            Constrained += group.Length;
        }

        private HyperDashEvaluation Evaluate(int i, HyperDashContext context)
            => HyperDashCalculator.Evaluate(events[i].TimeMs, X[i], events[i + 1].TimeMs, X[i + 1], context);

        private bool Preserves(int first, int last)
        {
            // Continue across the selection boundary until both direction and excess distance converge.
            int start = Math.Max(0, first - 1);
            var context = contexts[start];
            int end = start;
            while (end + 1 < X.Length)
            {
                var pair = Evaluate(end, context);
                if (pair.State.IsHyperDash != hypers[end]) return false;
                context = pair.NextContext;
                end++;
                if (end > last && context.LastDirection == contexts[end].LastDirection && context.LastExcess == contexts[end].LastExcess) break;
            }
            for (int i = start; i < end; i++) contexts[i + 1] = Evaluate(i, contexts[i]).NextContext;
            return true;
        }
    }
}
