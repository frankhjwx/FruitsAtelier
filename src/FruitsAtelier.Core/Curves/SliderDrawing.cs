namespace FruitsAtelier.Core;

public enum FlowDirection { Incoming, Outgoing, Both }

public sealed record FreehandOptions
{
    public bool Hold { get; init; } = true;
    public int Stabilization { get; init; } = 40;
    public int Smoothing { get; init; } = 50;
}

public sealed record SliderDrawingOptions
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CurveSnap { get; init; }
    public bool FlowSnap { get; init; }
    public bool IgnoreHyperJumps { get; init; } = true;
    public double SkipSliderBeats { get; init; } = .5;
    public bool Mirror { get; init; }
    public bool Locked { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public FlowDirection Direction => FlowDirection.Incoming;
    [System.Text.Json.Serialization.JsonIgnore]
    public int Strength => 50;
    [System.Text.Json.Serialization.JsonIgnore]
    public double SnapTolerance => 2 + Strength * .45;
    public int Selected { get; init; }
    public CurvePreset[] Presets { get; init; } = CurvePreset.Examples();

    public SliderDrawingOptions Validated()
    {
        var presets = (Presets ?? []).Where(p => p is { Duration: > 0, Offsets.Length: SliderDrawing.Count }
            && double.IsFinite(p.Duration) && p.Offsets.All(double.IsFinite)).Take(8).ToArray();
        return this with
        {
            Presets = presets, Selected = Math.Clamp(Selected, 0, Math.Max(0, presets.Length - 1)),
            CurveSnap = false,
            SkipSliderBeats = double.IsFinite(SkipSliderBeats) ? Math.Clamp(SkipSliderBeats, 0, 4) : .5
        };
    }
}

// Offsets are measured horizontally from the endpoint chord at equal time intervals.
// A vertical chord (identical head and tail X) has the same representation as any other.
public sealed record CurvePreset(double Duration, double[] Offsets, bool Proportional = false)
{
    public static CurvePreset Sample(CurveTrack track)
    {
        var first = track.Nodes[0]; var last = track.Nodes[^1];
        double duration = last.TimeMs - first.TimeMs;
        var offsets = new double[SliderDrawing.Count];
        for (int i = 1; i < offsets.Length - 1; i++)
        {
            double t = (double)i / (offsets.Length - 1);
            offsets[i] = CurveMath.PositionAtTime(track, first.TimeMs + duration * t) - (first.X + (last.X - first.X) * t);
        }
        return new(duration, offsets);
    }

    internal static CurvePreset[] Examples()
    {
        static CurvePreset Shape(Func<double, double> f) => new(500,
            Enumerable.Range(0, SliderDrawing.Count).Select(i => f(i / (SliderDrawing.Count - 1d))).ToArray());
        return [Shape(t => 128 * t * (1 - t)), Shape(t => 320 * t * (1 - t)), Shape(t => 55 * Math.Sin(2 * Math.PI * t))];
    }
}

public static class SliderDrawing
{
    public const int Count = 33;
    private const int Last = Count - 1;
    private const double TimeToleranceMs = 1e-7;

    public static double[] Stroke(IReadOnlyList<MapPoint> points, FreehandOptions options, bool simplify)
    {
        var offsets = new double[Count];
        var start = points[0]; var end = points[^1];
        if (end.TimeMs <= start.TimeMs) return offsets;
        int j = 1;
        for (int i = 1; i < Last; i++)
        {
            var chord = MapPoint.Lerp(start, end, (double)i / Last);
            while (j < points.Count - 1 && points[j].TimeMs < chord.TimeMs) j++;
            var a = points[j - 1]; var b = points[j];
            offsets[i] = a.X + (b.X - a.X) * ((chord.TimeMs - a.TimeMs) / (b.TimeMs - a.TimeMs)) - chord.X;
        }
        // Filtering in map time makes slow and fast strokes with the same shape comparable.
        for (int pass = 0; pass < (options.Smoothing + 9) / 10; pass++)
        {
            double left = 0;
            for (int i = 1; i < Last; i++)
            {
                double current = offsets[i];
                offsets[i] = (left + current * 2 + offsets[i + 1]) / 4;
                left = current;
            }
        }
        if (simplify)
        {
            double sum = 0, weight = 0;
            for (int i = 1; i < Last; i++)
            {
                double u = (double)i / Last, basis = 4 * u * (1 - u);
                sum += offsets[i] * basis;
                weight += basis * basis;
            }
            double height = sum / weight;
            // A pause should not turn an intentional S bend into a straight line.
            if (offsets.Min() >= -5 || offsets.Max() <= 5)
                for (int i = 1; i < Last; i++)
                {
                    double u = (double)i / Last;
                    offsets[i] = Math.Abs(height) < 4 ? 0 : 4 * height * u * (1 - u);
                }
        }
        return offsets;
    }
    private static int After(DistanceSnap.Reference[] references, double time)
    {
        int lo = 0, hi = references.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (references[mid].Start.TimeMs <= time) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    private static double? Tangent(DistanceSnap.Reference reference, bool entering, IReadOnlyDictionary<Guid, CurveTrack>? curves)
    {
        if (curves == null || !curves.TryGetValue(reference.Id, out var track)) return null;
        double dt = Math.Min(.1, (track.Nodes[^1].TimeMs - track.Nodes[0].TimeMs) * .001);
        double t = entering ? CurveMath.EndTimeMs(track) : track.Nodes[0].TimeMs;
        if (entering) dt = -dt;
        return (CurveMath.PositionAtTime(track, t + dt) - CurveMath.PositionAtTime(track, t)) / dt;
    }

    public readonly record struct FlowProjection(MapPoint Origin, double Tangent, double Change = 0)
    {
        public double XAt(double time)
        {
            double dt = time - Origin.TimeMs;
            return Origin.X + dt * (Tangent + Change * Math.Abs(dt));
        }

        public bool IsHyper(double time, double x, HyperDashContext? movement) => movement is { } context
            && HyperDashCalculator.Evaluate(Origin.TimeMs, Origin.X, time, x, context).State.IsHyperDash;
    }

    public static FlowProjection? IncomingFlow(double time, DistanceSnap.Reference[] references,
        IReadOnlyDictionary<Guid, CurveTrack>? curves, TimingMap.Lookup? timing, double previewBeatMs = double.PositiveInfinity)
        => ProjectIncoming(After(references, time) - 1, time, references, curves, timing, previewBeatMs);

    public static FlowProjection? SelectionFlow(double viewEnd, double? selectionStart, DistanceSnap.Reference[] references,
        IReadOnlyDictionary<Guid, CurveTrack> curves, TimingMap.Lookup timing)
    {
        if (selectionStart is double time)
        {
            // Replay the guide before this placement, excluding everything at or after its start.
            int count = After(references, Math.BitDecrement(time));
            return ProjectIncoming(count - 1, time, references.AsSpan(0, count), curves, timing);
        }

        int index = After(references, viewEnd) - 1;
        return index < 0 ? null : ProjectIncoming(index, references[index].End.TimeMs, references, curves, timing);
    }

    private static FlowProjection? ProjectIncoming(int index, double time, ReadOnlySpan<DistanceSnap.Reference> references,
        IReadOnlyDictionary<Guid, CurveTrack>? curves, TimingMap.Lookup? timing, double previewBeatMs = double.PositiveInfinity)
    {
        if (index < 0) return null;
        var source = references[index];
        double start = source.End.TimeMs;
        if (time < start) return null;
        double limit = ThreeBeatsAfter(start);
        if (time > limit || index + 1 < references.Length && references[index + 1].Start.TimeMs <= limit) return null;

        // Empty space between objects starts a new pattern. The duration of a slider is part of the pattern.
        if (source.Start == source.End)
        {
            if (index < 1 || start > ThreeBeatsAfter(references[index - 1].End.TimeMs)) return null;
            var previous = references[index - 1];
            if (previous.Start == previous.End
                && (index < 2 || previous.Start.TimeMs > ThreeBeatsAfter(references[index - 2].End.TimeMs))) return null;
        }
        return Project(references, index, -1, curves, requireTurn: true);

        double ThreeBeatsAfter(double t) => (timing?.OffsetBeats(t, 3) ?? t + 3 * previewBeatMs) + TimeToleranceMs;
    }

    public static double? FlowX(double time, DistanceSnap.Reference[] references, FlowDirection direction,
        IReadOnlyDictionary<Guid, CurveTrack>? curves = null, HyperDashContext? movement = null, double? cursorX = null)
    {
        int before = After(references, Math.BitDecrement(time)) - 1, after = After(references, time);
        var previous = before >= 0 && references[before].End.TimeMs < time ? references[before] : null;
        var next = after < references.Length ? references[after] : null;
        bool interpolate = direction == FlowDirection.Both && previous != null && next != null;
        var incoming = previous == null || direction == FlowDirection.Outgoing ? null : Project(references, before, -1, curves, requireTurn: direction == FlowDirection.Incoming);
        var outgoing = next == null || direction == FlowDirection.Incoming ? null : Project(references, after, 1, curves);

        double x;
        if (interpolate && previous != null && next != null)
        {
            // Match known tangents at both ends of the gap, using the chord for a missing tangent.
            var a = previous.End; var b = next.Start;
            double dt = b.TimeMs - a.TimeMs, dx = b.X - a.X, u = (time - a.TimeMs) / dt;
            double left = incoming?.Tangent * dt - dx ?? 0, right = dx - outgoing?.Tangent * dt ?? 0;
            x = a.X + u * dx + u * (1 - u) * ((1 - u) * left + u * right);
        }
        else if (incoming is { } enter) x = enter.XAt(time);
        else if (outgoing is { } exit) x = exit.XAt(time);
        else return null;

        if (movement is { } context && (CrossesHyper(x, context) || cursorX is double raw && CrossesHyper(raw, context))) return null;
        return x;

        bool CrossesHyper(double position, HyperDashContext context)
        {
            if (previous != null)
            {
                var from = previous.End;
                var jump = HyperDashCalculator.Evaluate(from.TimeMs, from.X, time, position, context);
                if (direction != FlowDirection.Outgoing && jump.State.IsHyperDash) return true;
                context = jump.NextContext;
            }
            return direction != FlowDirection.Incoming && next != null
                && HyperDashCalculator.Evaluate(time, position, next.Start.TimeMs, next.Start.X, context).State.IsHyperDash;
        }
    }

    private static FlowProjection? Project(ReadOnlySpan<DistanceSnap.Reference> references, int index, int step,
        IReadOnlyDictionary<Guid, CurveTrack>? curves, bool requireTurn = false)
    {
        var source = references[index];
        var a = step < 0 ? source.End : source.Start;
        if (source.End.TimeMs > source.Start.TimeMs)
        {
            double chord = (source.End.X - source.Start.X) / (source.End.TimeMs - source.Start.TimeMs);
            if (curves == null || !curves.TryGetValue(source.Id, out var track)) return new(a, chord);
            double tangent = Tangent(source, step < 0, curves) ?? chord;
            if (step > 0) return new(a, tangent);
            // Match the exit tangent and the displacement over the final span, including reversed repeats.
            double duration = track.Nodes[^1].TimeMs - track.Nodes[0].TimeMs;
            if (duration <= 0) return null;
            double spanSpeed = (track.Nodes[^1].X - track.Nodes[0].X) / duration * (track.SpanCount % 2 == 0 ? -1 : 1);
            return new(a, tangent, (tangent - spanSpeed) / duration);
        }
        int second = index + step, third = second + step;
        if ((uint)second >= (uint)references.Length) return null;
        var neighbour = references[second];
        var b = step < 0 ? neighbour.End : neighbour.Start;
        double gap = (b.TimeMs - a.TimeMs) * step;
        if (gap <= 0) return null;
        double speed = (b.X - a.X) * step / gap;
        // A slider supplies both endpoints of the preceding interval even if there are only two objects.
        MapPoint c;
        if (neighbour.Start.TimeMs < neighbour.End.TimeMs)
            c = step < 0 ? neighbour.Start : neighbour.End;
        else
        {
            if ((uint)third >= (uint)references.Length) return requireTurn ? null : new(a, speed);
            c = step < 0 ? references[third].End : references[third].Start;
        }
        double priorGap = (c.TimeMs - b.TimeMs) * step;
        // Subtracting absolute beat times can put a snapped 2:1 pair just over the inclusive limit.
        if (priorGap <= 0 || Math.Max(gap, priorGap) > 2 * Math.Min(gap, priorGap) + TimeToleranceMs)
            return requireTurn ? null : new(a, speed);
        double prior = (c.X - b.X) * step / priorGap;
        if (requireTurn && Math.Abs(speed - prior) * Math.Min(gap, priorGap) < 1e-7) return null;
        // Interval speeds belong at their midpoints. Integrate their change once from the last fruit.
        double change = (speed - prior) / (gap + priorGap);
        return new(a, speed + change * gap, change);
    }

    public static (double? In, double? Out) Slopes(MapPoint start, MapPoint end,
        DistanceSnap.Reference[] references, FlowDirection direction, IReadOnlyDictionary<Guid, CurveTrack>? curves = null,
        HyperDashContext? movement = null)
    {
        int before = After(references, start.TimeMs) - 1, after = After(references, end.TimeMs);
        while (before >= 0 && Math.Abs(references[before].Start.TimeMs - start.TimeMs) <= 2
            && references[before].Start == references[before].End) before--;
        double? incoming = null, outgoing = null;
        if (before >= 0)
        {
            var from = references[before].End;
            var delta = start - from;
            bool hyper = false;
            if (delta.TimeMs > 0 && movement is { } context)
            {
                var jump = HyperDashCalculator.Evaluate(from.TimeMs, from.X, start.TimeMs, start.X, context);
                movement = jump.NextContext;
                hyper = jump.State.IsHyperDash;
            }
            if (!hyper && direction != FlowDirection.Outgoing)
            {
                if (Math.Abs(delta.TimeMs) < .001 && Math.Abs(delta.X) < .01) incoming = Tangent(references[before], true, curves);
                else if (delta.TimeMs > 0) incoming = delta.X / delta.TimeMs;
            }
        }
        if (direction != FlowDirection.Incoming)
        {
            if (after > 0 && Math.Abs(references[after - 1].Start.TimeMs - end.TimeMs) < .001
                && Math.Abs(references[after - 1].Start.X - end.X) < .01)
                outgoing = Tangent(references[after - 1], false, curves);
            if (!outgoing.HasValue && after < references.Length)
            {
                var to = references[after].Start;
                var delta = to - end;
                if (movement is { } context)
                {
                    // The provisional endpoints are available before fitting and converting the slider.
                    var tail = HyperDashCalculator.Evaluate(start.TimeMs, start.X, end.TimeMs, end.X, context).NextContext;
                    if (HyperDashCalculator.Evaluate(end.TimeMs, end.X, to.TimeMs, to.X, tail).State.IsHyperDash)
                        return (incoming, null);
                }
                outgoing = delta.X / delta.TimeMs;
            }
        }
        return (incoming, outgoing);
    }

    public static bool Apply(CurveTrack track, SliderDrawingOptions options, double[]? stroke,
        (double? In, double? Out) flow, bool preserveUnmatched = false, int smoothing = 50)
    {
        var first = track.Nodes[0]; var last = track.Nodes[^1];
        double dt = last.TimeMs - first.TimeMs, dx = last.X - first.X;
        if (dt < CurveMath.MinimumAnchorSpacingMs * Last) return false;
        double[]? chosen = stroke;
        double best = stroke is null ? double.PositiveInfinity : Math.Pow(options.SnapTolerance, 2);
        bool locked = options.CurveSnap && options.Locked;
        if (options.CurveSnap && options.Selected < options.Presets.Length)
        {
            var preset = options.Presets[options.Selected];
            double scale = preset.Proportional ? dt / preset.Duration : 1;
            if (stroke != null)
            {
                // Compare deviations from the chord, so a sloping chord or an S bend still has a meaningful side.
                double dot = 0, energy = 0;
                for (int i = 1; i < Last; i++)
                {
                    dot += stroke[i] * preset.Offsets[i];
                    energy += preset.Offsets[i] * preset.Offsets[i];
                }
                // Below two map units of projected movement, keep the sampled orientation.
                if (dot < -2 * Math.Sqrt(energy * (Last - 1))) scale = -scale;
            }
            if (options.Mirror) scale = -scale;
            var candidate = new double[Count];
            for (int i = 1; i < Last; i++) candidate[i] = preset.Offsets[i] * scale;
            Consider(candidate);
        }
        if (options.FlowSnap && !locked && (flow.In.HasValue || flow.Out.HasValue))
        {
            double a = flow.In is double enter ? enter * dt - dx : dx - flow.Out!.Value * dt;
            double b = flow.Out is double exit ? dx - exit * dt : a;
            var candidate = new double[Count];
            for (int i = 1; i < Last; i++)
            {
                double u = i / (double)Last;
                candidate[i] = u * (1 - u) * ((1 - u) * a + u * b);
            }
            // Do not extrapolate a very short gap into an off-screen excursion.
            if (candidate.All(x => Math.Abs(x) <= 512)) Consider(candidate);
        }
        if (chosen is null || preserveUnmatched && ReferenceEquals(chosen, stroke)) return false;
        Fit(track, first, last, chosen, ReferenceEquals(chosen, stroke) ? .6 + smoothing * .05 : .25);
        return true;

        void Consider(double[] candidate)
        {
            double error = 0;
            for (int i = 1; i < Last; i++)
            {
                double difference = candidate[i] - (stroke?[i] ?? 0);
                error += difference * difference / (Last - 1);
            }
            if (error < best || locked && double.IsFinite(error)) { chosen = candidate; best = error; }
        }
    }

    private static void Fit(CurveTrack track, Anchor first, Anchor last, double[] offsets, double tolerance)
    {
        double dt = last.TimeMs - first.TimeMs, dx = last.X - first.X;
        double X(int i) => first.X + dx * i / Last + offsets[i];
        double Slope(int i) => i switch
        {
            0 => (-11 * X(0) + 18 * X(1) - 9 * X(2) + 2 * X(3)) / 6,
            Last => (11 * X(Last) - 18 * X(Last - 1) + 9 * X(Last - 2) - 2 * X(Last - 3)) / 6,
            _ => (X(i + 1) - X(i - 1)) / 2
        };
        track.Nodes.Clear();
        track.Nodes.Add(first);
        Append(0, Last);

        void Append(int start, int end)
        {
            int span = end - start, split = -1;
            double a = X(start), b = X(end), left = Slope(start) * span / 3, right = Slope(end) * span / 3;
            double worst = tolerance;
            for (int i = start + 1; i < end; i++)
            {
                double u = (double)(i - start) / span, v = 1 - u;
                double estimated = v*v*v*a + 3*v*v*u*(a+left) + 3*v*u*u*(b-right) + u*u*u*b;
                double error = Math.Abs(X(i) - estimated);
                if (error > worst) { worst = error; split = i; }
            }
            if (split > 0) { Append(start, split); Append(split, end); return; }
            var head = track.Nodes[^1];
            var tail = end == Last ? last : new Anchor { X = b, TimeMs = first.TimeMs + dt * end / Last };
            head.OutgoingCurve = null;
            head.OutgoingKind = CurveKind.Bezier;
            head.HandleOut = new(dt * span / Last / 3, left);
            tail.HandleIn = new(-head.HandleOut.TimeMs, -right);
            track.Nodes.Add(tail);
        }
    }
}
