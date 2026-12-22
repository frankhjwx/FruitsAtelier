using System.Globalization;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const uint OsuSelectionColour = 0xFFA600;

    private sealed class OsuCanvasObject
    {
        public required Guid Id;
        public double Start, End, X, Y, DistanceVelocity;
        public int Order, Flags, Number, Colour, Stack, Spans = 1;
        public string NumberText = "";
        public bool Spinner;
        public IReadOnlyList<SliderPathPoint> Path = [];
        private System.Numerics.Vector2[]? strokePath;
        public System.Numerics.Vector2[] StrokePath => strokePath ??= Path.Select(p => new System.Numerics.Vector2((float)p.X, (float)p.GeometryY)).ToArray();
        public double[] Distances = [];
        public double TickDistance, TickEndDistance, TickLength;
    }

    private object? osuCanvasSource;
    private double osuCanvasAr = double.NaN, osuCanvasCs;
    private OsuCanvasObject[] osuCanvasObjects = [];
    private OsuCanvasObject[] osuAuthoredObjects = [];
    private double[] osuCanvasMaximumEnds = [];
    private readonly List<int> osuCanvasVisible = [];
    private Comparison<int>? osuCanvasLayerComparison;
    private double osuCanvasLayerTime;
    private ImportedSlider? osuDraftPathSource;
    private int osuDraftPathCount;
    private char osuDraftPathType;
    private (double X, double Y)? osuDraftPathPointer;
    private IReadOnlyList<SliderPathPoint> osuDraftPath = [];
    private System.Numerics.Vector2[] osuDraftStrokePath = [];
    private ImportedSlider? osuDraftCandidate;
    private (TimingMap.Lookup? Timing, bool Snap, int Divisor, double Multiplier) osuDraftInputs;
    private double osuCanvasZoom = 1, osuCanvasPanX, osuCanvasPanY;
    internal Rect OsuToolbarZoomBounds => zoomSlider;
    internal Rect OsuMovementAnalysisBounds { get; private set; }
    internal Rect OsuCanvasBounds
    {
        get
        {
            float scale = Math.Max(.01f, Math.Min((plot.Width - 32) / 512, (plot.Height - 32) / 384)) * (float)osuCanvasZoom;
            return new(plot.X + (plot.Width - 512 * scale) / 2 + (float)osuCanvasPanX, plot.Y + (plot.Height - 384 * scale) / 2 + (float)osuCanvasPanY, 512 * scale, 384 * scale);
        }
    }
    internal void ZoomOsuCanvasAt(float x, float y, double factor)
    {
        var point = OsuCanvasPoint(x, y);
        osuCanvasZoom = Math.Clamp(osuCanvasZoom * factor, .25, 4);
        var next = OsuCanvasScreen(point.X, point.Y);
        osuCanvasPanX += x - next.X; osuCanvasPanY += y - next.Y;
    }
    internal (double X, double Y) OsuCanvasPoint(float x, float y)
    {
        var r = OsuCanvasBounds;
        return ((x - r.X) * 512 / r.Width, (y - r.Y) * 384 / r.Height);
    }
    internal (float X, float Y) OsuCanvasScreen(double x, double y)
    {
        var r = OsuCanvasBounds;
        return (r.X + (float)x * r.Width / 512, r.Y + (float)y * r.Height / 384);
    }
    private double OsuCanvasPreempt => Document.ApproachRate <= 5 ? 1800 - Document.ApproachRate * 120 : 1200 - (Document.ApproachRate - 5) * 150;
    private float OsuApproachOpacity(double start) =>
        (float)Math.Clamp((osuCanvasLayerTime - start + OsuCanvasPreempt) / Math.Min(400, OsuCanvasPreempt), 0, 1);
    private double OsuCanvasRadius => Math.Max(1, 54.4 - 4.48 * Document.CircleSize);

    private void EnsureOsuCanvasObjects()
    {
        object? source = (object?)playableExport ?? conversion;
        if (ReferenceEquals(source, osuCanvasSource) && osuCanvasAr == Document.ApproachRate && osuCanvasCs == Document.CircleSize) return;
        osuCanvasSource = source; osuCanvasAr = Document.ApproachRate; osuCanvasCs = Document.CircleSize;
        var output = playableExport;
        bool gesture = output is null && contentDragPreview && Document.BeatmapRandomizer is { Active: true };
        osuCanvasObjects = BuildOsuCanvasObjects(output, gesture);
        osuAuthoredObjects = output?.BeforeRandomization is not null || gesture
            ? BuildOsuCanvasObjects(output?.BeforeRandomization, false) : osuCanvasObjects;
        osuCanvasMaximumEnds = new double[osuCanvasObjects.Length];
        double maximum = double.NegativeInfinity;
        for (int i = 0; i < osuCanvasObjects.Length; i++) osuCanvasMaximumEnds[i] = maximum = Math.Max(maximum, osuCanvasObjects[i].End);

    }

    private OsuCanvasObject[] BuildOsuCanvasObjects(OsuWriteResult? exported, bool gesture)
    {
        var offsets = gesture ? playableObjects.Where(o => o.Kind == CatchObjectKind.Fruit && o.EventIndex == 0)
            .ToDictionary(o => o.SourceId, o => o.X) : null;
        var before = exported?.BeforeRandomization?.ReadBack.ImportedSliders.ToDictionary(s => s.SourceOrder);
        var map = exported?.ReadBack ?? Document;
        var sliders = conversion?.Sliders.ToDictionary(s => s.SourceId) ?? [];
        var importedSources = Document.ImportedSliders.ToDictionary(s => s.Id);
        var items = new List<OsuCanvasObject>();
        foreach (var f in map.Fruits)
        {
            Guid id = exported is { } output && f.SourceOrder >= 0 && f.SourceOrder < output.ObjectSources.Count ? output.ObjectSources[f.SourceOrder] : f.Id;
            items.Add(new() { Id = id, Start = f.TimeMs, End = f.TimeMs, X = offsets?.GetValueOrDefault(id, f.X) ?? f.X, Y = f.Y, Order = f.SourceOrder, Flags = Flags(f.OriginalLine) });
        }
        var timing = new TimingMap.Lookup(map);
        foreach (var s in map.ImportedSliders)
        {
            Guid id = exported is { } output && s.SourceOrder >= 0 && s.SourceOrder < output.ObjectSources.Count ? output.ObjectSources[s.SourceOrder] : s.Id;
            sliders.TryGetValue(id, out var converted);
            if (converted is not { IsImported: true } || exported is not null
                && (!importedSources.TryGetValue(id, out var original) || s.OriginalLine != original.OriginalLine)) converted = null;
            var drawn = !osuShowProcessedSliders && (before is null || before.GetValueOrDefault(s.SourceOrder)?.OriginalLine == s.OriginalLine)
                && importedSources.TryGetValue(id, out var authored)
                ? authored.RandomizationSource : null;
            var path = drawn is not null ? ImportedSliderConverter.Path(drawn)
                : converted?.Path ?? ImportedSliderConverter.Path(s);
            var state = timing.At(s.TimeMs);
            double duration = converted?.DurationMs ?? ImportedSliderConverter.DurationMs(map, s);
            double tick = converted?.TickDistance ?? 100 * map.EffectiveSliderMultiplier * state.SliderVelocityMultiplier / (map.SliderTickRate > 0 ? map.SliderTickRate : 1);
            if (drawn is not null && duration > 0)
                tick = drawn.PixelLength * s.SpanCount / duration * state.BeatLengthMs / (map.SliderTickRate > 0 ? map.SliderTickRate : 1);
            if (!state.GenerateTicks) tick = 0;
            items.Add(Slider(id, s.TimeMs, duration, s.SourceOrder, Flags(s.OriginalLine), s.SpanCount, path, tick));
        }
        if (exported is null)
            foreach (var t in map.Tracks)
                if (sliders.TryGetValue(t.Id, out var s))
                    items.Add(Slider(t.Id, s.StartTimeMs, s.DurationMs, t.SourceOrder, Flags(t.OriginalLine), s.SpanCount, s.Path, s.TickDistance));
        foreach (var s in map.BananaShowers)
            items.Add(new() { Id = s.Id, Start = s.TimeMs, End = s.EndTimeMs, X = 256, Y = 192, Spinner = true, Order = s.SourceOrder, Flags = Flags(s.OriginalLine) });
        if (offsets is not null)
            foreach (var o in items)
                if (o.Path.Count > 0 && offsets.TryGetValue(o.Id, out double x))
                {
                    double dx = x - o.X;
                    o.Path = o.Path.Select(p => p with { X = p.X + dx }).ToArray();
                    o.X = x;
                }
        var objects = items.OrderBy(i => i.Start).ThenBy(i => i.Order).ToArray();
        int number = 0, colour = -1;
        bool afterSpinner = false;
        foreach (var o in objects)
        {
            if (!o.Spinner && (number == 0 || afterSpinner || (o.Flags & 4) != 0)) { number = 0; colour += 1 + ((o.Flags >> 4) & 7); }
            o.Number = o.Spinner ? 0 : ++number; o.NumberText = o.Number.ToString(CultureInfo.InvariantCulture);
            o.Colour = Math.Max(0, colour); afterSpinner = o.Spinner;
        }
        ApplyOsuCanvasStacking(objects);
        return objects;

        static int Flags(string? line) => line?.Split(',') is { Length: > 3 } p && int.TryParse(p[3], out int flags) ? flags : 0;
        static OsuCanvasObject Slider(Guid id, double start, double duration, int order, int flags, int spans, IReadOnlyList<SliderPathPoint> path, double tick)
        {
            var distances = new double[path.Count];
            for (int i = 1; i < path.Count; i++) distances[i] = distances[i - 1] + Math.Sqrt(Math.Pow(path[i].X - path[i - 1].X, 2) + Math.Pow(path[i].GeometryY - path[i - 1].GeometryY, 2));
            double tickLength = distances.Length > 0 ? Math.Min(100000, distances[^1]) : 0;
            double tickEnd = duration > 0 ? tickLength * (1 - 10 * spans / duration) : 0;
            return new() { Id = id, Start = start, End = start + duration, Order = order, Flags = flags, Spans = Math.Max(1, spans), Path = path, Distances = distances, TickDistance = tick, TickEndDistance = tickEnd, TickLength = tickLength, X = path.Count > 0 ? path[0].X : 256, Y = path.Count > 0 ? path[0].GeometryY : 192 };
        }
    }

    private void ApplyOsuCanvasStacking(OsuCanvasObject[] objects)
    {
        double leniency = .7;
        foreach (var section in Document.OriginalSections)
            if (section.Name.Equals("General", StringComparison.OrdinalIgnoreCase))
                foreach (var line in section.Lines)
                    if (line.Split(':', 2) is { Length: 2 } p && p[0].Trim() == "StackLeniency" && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) leniency = v;
        float threshold = (int)OsuCanvasPreempt * (float)leniency;
        for (int i = objects.Length - 1; i > 0; i--)
        {
            var current = objects[i];
            if (current.Spinner || current.Stack != 0) continue;
            bool sliderBranch = current.Path.Count > 0;
            for (int n = i - 1; n >= 0; n--)
            {
                var previous = objects[n];
                if (previous.Spinner) continue;
                if (sliderBranch ? current.Start - previous.Start > threshold : (int)current.Start - (int)previous.End > threshold) break;
                var tail = OsuPathPosition(previous, previous.Spans % 2 == 0 ? 0 : 1);
                if (sliderBranch)
                {
                    if (Distance(tail.X, tail.Y, current.X, current.Y) < 3) { previous.Stack = current.Stack + 1; current = previous; }
                    continue;
                }
                if (previous.Path.Count > 0 && Distance(tail.X, tail.Y, current.X, current.Y) < 3)
                {
                    int offset = current.Stack - previous.Stack + 1;
                    for (int j = n + 1; j <= i; j++)
                        if (Distance(tail.X, tail.Y, objects[j].X, objects[j].Y) < 3) objects[j].Stack -= offset;
                    break;
                }
                if (Distance(previous.X, previous.Y, current.X, current.Y) < 3) { previous.Stack = current.Stack + 1; current = previous; }
            }
        }
    }
    private static double Distance(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
    private static (double X, double Y) OsuPathPosition(OsuCanvasObject o, double progress)
    {
        if (o.Path.Count == 0) return (o.X, o.Y);
        double distance = Math.Clamp(progress, 0, 1) * o.Distances[^1];
        int index = Array.BinarySearch(o.Distances, distance);
        if (index < 0) index = ~index;
        if (index <= 0) return (o.Path[0].X, o.Path[0].GeometryY);
        if (index >= o.Path.Count) return (o.Path[^1].X, o.Path[^1].GeometryY);
        double amount = (distance - o.Distances[index - 1]) / Math.Max(.00001, o.Distances[index] - o.Distances[index - 1]);
        return (o.Path[index - 1].X + (o.Path[index].X - o.Path[index - 1].X) * amount, o.Path[index - 1].GeometryY + (o.Path[index].GeometryY - o.Path[index - 1].GeometryY) * amount);
    }
    private void RefreshOsuCanvasVisible()
    {
        EnsureOsuCanvasObjects();
        osuCanvasVisible.Clear();
        double now = LazerPresentationTime;
        int low = 0, high = osuCanvasMaximumEnds.Length;
        while (low < high) { int mid = (low + high) / 2; if (osuCanvasMaximumEnds[mid] < now - 700) low = mid + 1; else high = mid; }
        for (int i = low; i < osuCanvasObjects.Length && osuCanvasObjects[i].Start <= now + OsuCanvasPreempt; i++)
            if (osuCanvasObjects[i].End + 700 > now) osuCanvasVisible.Add(i);
        osuCanvasLayerTime = now;
        if (osuCanvasVisible.Count > 1) osuCanvasVisible.Sort(osuCanvasLayerComparison ??= CompareOsuCanvasLayers);
    }

    private int CompareOsuCanvasLayers(int left, int right)
    {
        var a = osuCanvasObjects[left]; var b = osuCanvasObjects[right];
        double aDistance = Math.Min(Math.Abs(a.Start - osuCanvasLayerTime), Math.Abs(a.End - osuCanvasLayerTime));
        double bDistance = Math.Min(Math.Abs(b.Start - osuCanvasLayerTime), Math.Abs(b.End - osuCanvasLayerTime));
        int distance = aDistance.CompareTo(bDistance);
        // Picking visits front to back; drawing traverses the same list in reverse.
        return distance != 0 ? distance : left.CompareTo(right);
    }
    internal Guid? OsuCanvasHit(float x, float y)
    {
        RefreshOsuCanvasVisible();
        var point = OsuCanvasPoint(x, y);
        if (!ReferenceEquals(osuAuthoredObjects, osuCanvasObjects))
        {
            double hitRadius = OriginHitRadius * 512 / OsuCanvasBounds.Width;
            foreach (int index in osuCanvasVisible)
            {
                var o = osuAuthoredObjects[index];
                var result = osuCanvasObjects[index];
                if (o.Spinner || o.Id != result.Id || !CanSelectSlider(o.Id) || OsuApproachOpacity(o.Start) <= 0) continue;
                double shift = -o.Stack * OsuCanvasRadius / 10;
                double resultShift = -result.Stack * OsuCanvasRadius / 10;
                if (LazerPresentationTime < o.Start + 700 && HitOrigin(o.X, o.Y, result.X, result.Y)) return o.Id;
                if (o.Path.Count > 0 && result.Path.Count > 0 && LazerPresentationTime < o.End + 700
                    && HitOrigin(o.Path[^1].X, o.Path[^1].GeometryY, result.Path[^1].X, result.Path[^1].GeometryY)) return o.Id;

                bool HitOrigin(double ax, double ay, double bx, double by) =>
                    Distance(point.X, point.Y, ax + shift, ay + shift) <= hitRadius
                    && Distance(ax + shift, ay + shift, bx + resultShift, by + resultShift) > .001;
            }
        }
        foreach (int index in osuCanvasVisible)
        {
            var o = osuCanvasObjects[index];
            if (!CanSelectSlider(o.Id)) continue;
            double now = LazerPresentationTime;
            if (o.Spinner) { if (now < o.End + 240 && Distance(point.X, point.Y, 256, 192) < 160) return o.Id; continue; }
            double shift = -o.Stack * OsuCanvasRadius / 10;
            if (now < o.Start + 700 && Distance(point.X, point.Y, o.X + shift, o.Y + shift) <= OsuCanvasRadius) return o.Id;
            var tail = OsuPathPosition(o, o.Spans % 2 == 0 ? 0 : 1);
            if (o.Path.Count > 0 && Distance(point.X, point.Y, tail.X + shift, tail.Y + shift) <= OsuCanvasRadius) return o.Id;
            if (now >= o.End + 240) continue;
            for (int i = 1; i < o.Path.Count; i++)
            {
                var a = o.Path[i - 1]; var b = o.Path[i];
                double dx = b.X - a.X, dy = b.GeometryY - a.GeometryY;
                double p = Math.Clamp(((point.X - shift - a.X) * dx + (point.Y - shift - a.GeometryY) * dy) / Math.Max(.00001, dx * dx + dy * dy), 0, 1);
                if (Distance(point.X - shift, point.Y - shift, a.X + p * dx, a.GeometryY + p * dy) <= OsuCanvasRadius) return o.Id;
            }
        }
        return null;
    }

    private void DrawOsuCanvas(ICanvas c)
    {
        RefreshSliderSnapLabels();
        RefreshOsuCanvasVisible();
        var field = OsuCanvasBounds;
        float scale = field.Width / 512, radius = (float)OsuCanvasRadius * scale;
        c.Clip(CanvasRenderBounds);
        DrawOsuCanvasGrid(c);
        c.Stroke(field, 0xFFFFFF, 1);
        double now = LazerPresentationTime;
        int denseBodies = 0;
        foreach (int index in osuCanvasVisible)
            if (osuCanvasObjects[index] is { Path.Count: > 2048 } body && body.End + 240 > now)
                denseBodies++;
        c.PrepareSliderBodies(denseBodies, AudioPlaying);
        for (int n = osuCanvasVisible.Count - 1; n >= 0; n--)
        {
            var o = osuCanvasObjects[osuCanvasVisible[n]];
            float opacity = OsuApproachOpacity(o.Start);
            if (o.Spinner) { DrawOsuSpinner(c, o, opacity * FadeAfter(o.End, 240), now); continue; }
            double shift = -o.Stack * OsuCanvasRadius / 10;
            (float X, float Y) Point(double x, double y) => OsuCanvasScreen(x + shift, y + shift);
            var head = Point(o.X, o.Y);
            uint colour = OsuComboColour(o.Colour);
            var original = osuAuthoredObjects[osuCanvasVisible[n]];
            if (!ReferenceEquals(o, original) && o.Id == original.Id)
            {
                double originalShift = -original.Stack * OsuCanvasRadius / 10;
                if (Distance(original.X + originalShift, original.Y + originalShift, o.X + shift, o.Y + shift) > .001)
                {
                    var at = OsuCanvasScreen(original.X + originalShift, original.Y + originalShift);
                    beatmapOrigins.Add(new(at, head, opacity * FadeAfter(o.Start, 700), IsObjectSelected(o.Id)));
                }
                if (original.Path.Count > 0 && o.Path.Count > 0)
                {
                    var a = original.Path[^1]; var b = o.Path[^1];
                    if (Distance(a.X + originalShift, a.GeometryY + originalShift, b.X + shift, b.GeometryY + shift) > .001)
                    {
                        var at = OsuCanvasScreen(a.X + originalShift, a.GeometryY + originalShift);
                        beatmapOrigins.Add(new(at, Point(b.X, b.GeometryY), opacity * FadeAfter(o.End, 700), IsObjectSelected(o.Id)));
                    }
                }
            }
            if (o.Path.Count > 0)
            {
                float bodyOpacity = opacity * FadeAfter(o.End, 240);
                if (bodyOpacity > 0)
                {
                    var origin = Point(0, 0);
                    c.SliderBody(o.StrokePath, origin.X, origin.Y, scale, (float)OsuCanvasRadius * 2,
                        (skin ?? defaultSkin)?.SliderBorderColour ?? 0xFFFFFF, colour, bodyOpacity);
                }
                double spanDuration = (o.End - o.Start) / o.Spans;
                double elapsed = Math.Clamp(now - o.Start, 0, Math.Max(0, o.End - o.Start));
                int span = Math.Min(o.Spans - 1, (int)(elapsed / Math.Max(1, spanDuration)));
                double progress = elapsed / Math.Max(1, spanDuration) - span;
                if (span % 2 != 0) progress = 1 - progress;
                if (o.TickDistance > 0 && o.Distances[^1] > 0)
                    for (double d = o.TickDistance; d < o.TickEndDistance; d += o.TickDistance)
                    {
                        double fraction = d / o.TickLength;
                        if (now >= o.Start && (span % 2 == 0 ? fraction <= progress : fraction >= progress)) continue;
                        var p = OsuPathPosition(o, fraction); var at = Point(p.X, p.Y);
                        if (!((skin ?? defaultSkin)?.DrawOsuTexture(c, "sliderscorepoint", at.X, at.Y, 16 * scale, opacity: opacity) ?? false)) c.Circle(at.X, at.Y, 3 * scale, 0xFFFFFF, opacity: opacity);
                    }
                var tail = OsuPathPosition(o, 1); var tailScreen = Point(tail.X, tail.Y);
                var finalTail = OsuPathPosition(o, o.Spans % 2 == 0 ? 0 : 1); var finalTailScreen = Point(finalTail.X, finalTail.Y);
                DrawOsuCircle(c, finalTailScreen.X, finalTailScreen.Y, radius * 2, now >= o.End ? 0xFFFFFF : colour,
                    prefix: "sliderendcircle", opacity: opacity * FadeAfter(o.End, 700));
                int firstRepeat = Math.Max(1, (int)Math.Floor((now - 700 - o.Start) / Math.Max(1, spanDuration)) + 1);
                int lastRepeat = Math.Min(o.Spans - 1, Math.Max(1, span + 1));
                for (int repeat = firstRepeat; repeat <= lastRepeat; repeat++)
                {
                    double repeatTime = o.Start + repeat * spanDuration;
                    var repeatAt = repeat % 2 == 1 ? tailScreen : head;
                    DrawOsuCircle(c, repeatAt.X, repeatAt.Y, radius * 2, now >= repeatTime ? 0xFFFFFF : colour,
                        prefix: "sliderendcircle", opacity: opacity * FadeAfter(repeatTime, 700));
                }
                if (span < o.Spans - 1)
                {
                    var reverse = span % 2 == 0 ? tailScreen : head;
                    int from = span % 2 == 0 ? o.Path.Count - 1 : 0;
                    int to = span % 2 == 0 ? Math.Max(0, from - 1) : Math.Min(o.Path.Count - 1, 1);
                    float arrowAngle = (float)(Math.Atan2(o.Path[to].GeometryY - o.Path[from].GeometryY, o.Path[to].X - o.Path[from].X) * 180 / Math.PI);
                    if (!((skin ?? defaultSkin)?.DrawOsuTexture(c, "reversearrow", reverse.X, reverse.Y, radius * 1.5f, opacity: opacity, rotation: arrowAngle) ?? false))
                    {
                        float angle = arrowAngle * MathF.PI / 180;
                        float dx = MathF.Cos(angle) * radius * .3f, dy = MathF.Sin(angle) * radius * .3f;
                        c.Line(reverse.X - dx - dy, reverse.Y - dy + dx, reverse.X + dx, reverse.Y + dy, 0xFFFFFF, 3 * scale, opacity);
                        c.Line(reverse.X + dx, reverse.Y + dy, reverse.X - dx + dy, reverse.Y - dy - dx, 0xFFFFFF, 3 * scale, opacity);
                    }
                }
                if (now >= o.Start && now <= o.End)
                {
                    var ball = OsuPathPosition(o, progress); var at = Point(ball.X, ball.Y);
                    if (!((skin ?? defaultSkin)?.DrawOsuTexture(c, "sliderfollowcircle", at.X, at.Y, radius * 4, opacity: opacity) ?? false)) c.Circle(at.X, at.Y, radius * 1.8f, 0xFFFFFF, false, 2 * scale, opacity * .6f);
                    var beforeBall = OsuPathPosition(o, Math.Max(0, progress - .001));
                    var afterBall = OsuPathPosition(o, Math.Min(1, progress + .001));
                    float ballRotation = (float)(Math.Atan2(afterBall.Y - beforeBall.Y, afterBall.X - beforeBall.X) * 180 / Math.PI);
                    double velocity = o.Distances[^1] / Math.Max(.000001, spanDuration);
                    if (!((skin ?? defaultSkin)?.DrawSliderBall(c, at.X, at.Y, radius * 2, colour, now - o.Start, velocity, opacity, ballRotation) ?? false))
                        c.Circle(at.X, at.Y, radius * .85f, 0xFFFFFF, false, 4 * scale, opacity);
                }
            }
            float headOpacity = opacity * FadeAfter(o.Start, 700);
            if (headOpacity > 0)
                DrawOsuCircle(c, head.X, head.Y, radius * 2, now >= o.Start ? 0xFFFFFF : colour, o.Number, o.Path.Count > 0 ? "sliderstartcircle" : "hitcircle", headOpacity, o.NumberText);
            if (now < o.Start)
            {
                float approach = radius * (1 + 3 * (float)Math.Clamp((o.Start - now) / OsuCanvasPreempt, 0, 1));
                if (!((skin ?? defaultSkin)?.DrawOsuTexture(c, "approachcircle", head.X, head.Y, approach * 2 * 128 / 118, colour, opacity) ?? false)) c.Circle(head.X, head.Y, approach, colour, false, 2 * scale, opacity);
            }
            if (IsObjectSelected(o.Id))
            {
                if (sliderSnapLabels.TryGetValue(o.Id, out var snapLabels))
                {
                    var finalTail = o.Path.Count > 0 ? OsuPathPosition(o, o.Spans % 2 == 0 ? 0 : 1) : (X: o.X, Y: o.Y);
                    var at = Point(finalTail.X, finalTail.Y);
                    DrawSliderSnapCaption(c, snapLabels.StartPosition, head.X, head.Y, radius, CanvasRenderBounds);
                    bool coincident = Math.Abs(at.X - head.X) < radius * 2 && Math.Abs(at.Y - head.Y) < 18;
                    DrawSliderSnapCaption(c, snapLabels.EndPosition, at.X, at.Y, radius, CanvasRenderBounds, coincident ? 1 : 0);
                }
                float ringRadius = radius * 118 / 128;
                float ringWidth = Math.Max(1, 3 * scale);
                c.Circle(head.X, head.Y, ringRadius, OsuSelectionColour, false, ringWidth);
                if (o.Path.Count > 0)
                {
                    var tail = o.Path[^1];
                    var tailScreen = Point(tail.X, tail.GeometryY);
                    c.Circle(tailScreen.X, tailScreen.Y, ringRadius, OsuSelectionColour, false, ringWidth);
                }
            }
            float FadeAfter(double eventTime, double duration) => (float)Math.Clamp(1 - (now - eventTime) / duration, 0, 1);
        }
        DrawBeatmapOrigins(c);
        DrawOsuPlacementCircle(c);
        DrawOsuCanvasControls(c);
        DrawOsuMovementConnections(c);
        c.Unclip();
        DrawOsuDistanceSpacing(c);
    }

    private void DrawOsuMovementConnections(ICanvas c)
    {
        if (!movementAnalysis) return;
        EnsureDistanceLabelEvents();
        osuLinks.Clear();
        var objects = placementMovementObjects ?? playableObjects;
        EnsureMovementStates(objects);
        var breaks = MovementBreakPeriods();
        var timing = SnapTiming();
        OsuCanvasObject? ghost = null;
        if (placementGhost is { } candidate && PlacementGhostPoint() is not null && osuDraftSlider is null)
        {
            var p = OsuInputPoint(mouseX, mouseY, useDistance: true, useObjects: true);
            ghost = new() { Id = candidate.SourceId, Start = candidate.TimeMs, End = candidate.TimeMs, X = CanvasRandomizer is { Active: true } ? candidate.X : p.X, Y = p.Y };
            int low = 0, high = osuCanvasObjects.Length;
            while (low < high) { int middle = low + (high - low) / 2; if (osuCanvasObjects[middle].Start <= ghost.Start) low = middle + 1; else high = middle; }
            int next = low < osuCanvasObjects.Length ? low : -1;
            int previous = low - 1;
            if (previous >= 0) Connection(osuCanvasObjects[previous], ghost);
            if (next >= 0) Connection(ghost, osuCanvasObjects[next]);
        }
        foreach (int index in osuCanvasVisible)
        {
            if (index == 0) continue;
            var from = osuCanvasObjects[index - 1]; var to = osuCanvasObjects[index];
            if (ghost is not null && from.Start <= ghost.Start && to.Start > ghost.Start) continue;
            Connection(from, to);
        }
        PaintOsuLinks(c);

        void Connection(OsuCanvasObject from, OsuCanvasObject to)
        {
            float opacity = OsuApproachOpacity(to.Start) * (float)Math.Clamp(1 - (osuCanvasLayerTime - to.Start) / 240, 0, 1);
            if (opacity <= 0 || from.Spinner || to.Spinner || from.End > to.Start || !WithinOsuMovementRange(from.End, to.Start, timing)
                || breaks.Any(b => b.StartMs <= to.Start && b.EndMs >= from.End)) return;
            int low = 0, high = movementIndices.Length;
            while (low < high) { int middle = low + (high - low) / 2; if (objects[movementIndices[middle]].TimeMs < to.Start) low = middle + 1; else high = middle; }
            while (low < movementIndices.Length && objects[movementIndices[low]].TimeMs <= to.Start + .001
                && objects[movementIndices[low]].SourceId != to.Id) low++;
            if (low == 0 || low >= movementIndices.Length || objects[movementIndices[low]].SourceId != to.Id
                || objects[movementIndices[low]].TimeMs > to.Start + .001
                || objects[movementIndices[low - 1]].SourceId != from.Id
                || movementStates[movementIndices[low - 1]].Movement is not { } movement) return;
            var tail = OsuPathPosition(from, from.Spans % 2 == 1 ? 1 : 0);
            double fromShift = -from.Stack * OsuCanvasRadius / 10, toShift = -to.Stack * OsuCanvasRadius / 10;
            var a = OsuCanvasScreen(tail.X + fromShift, tail.Y + fromShift);
            var b = OsuCanvasScreen(to.X + toShift, to.Y + toShift);
            double? ratio = MovementLabelValue(objects[movementIndices[low - 1]], objects[movementIndices[low]]);
            osuLinks.Add(new(new(a.X, a.Y), new(b.X, b.Y), from.Id, to.Id, to.Start,
                MovementColour(movement.Mode), ratio, opacity));
        }
    }

    private uint OsuComboColour(int index)
    {
        var palette = beatmapColours.Length > 0 ? beatmapColours : (skin ?? defaultSkin)?.ComboColours ?? CatchSkin.DefaultComboColours;
        return palette[index % palette.Count];
    }

    private (uint Colour, int Number) OsuPlacementStyle(double time)
    {
        int low = 0, high = osuCanvasObjects.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (osuCanvasObjects[middle].Start <= time) low = middle + 1; else high = middle;
        }
        if (low == 0) return (OsuComboColour(0), 1);
        var previous = osuCanvasObjects[low - 1];
        double end = comboPreview is not null && osuDraftCandidate is { ControlPoints.Count: >= 2 } draft && draft.TimeMs == time
            ? time + ImportedSliderConverter.DurationMs(Document, draft, SnapTiming()) : time;
        bool newCombo = nextFruitNewCombo || previous.Spinner
            || comboPreview?.Preview(time, end, !LibrarySettings.PreserveSameTimeObjects) == true;
        return (OsuComboColour(previous.Colour + (newCombo ? 1 : 0)), newCombo ? 1 : previous.Number + 1);
    }

    private ImportedSlider? EnsureOsuDraftGeometry()
    {
        if (osuDraftSlider is not { } draft) return null;
        var inputs = (SnapTiming(), snap, divisor, Document.EffectiveSliderMultiplier);
        if (ReferenceEquals(osuDraftPathSource, draft) && osuDraftPathCount == draft.ControlPoints.Count
            && osuDraftPathPointer == osuDraftPointer && osuDraftPathType == draft.PathType && osuDraftInputs == inputs)
            return osuDraftCandidate;
        osuDraftPathSource = draft; osuDraftPathCount = draft.ControlPoints.Count;
        osuDraftPathPointer = osuDraftPointer; osuDraftPathType = draft.PathType; osuDraftInputs = inputs;
        var candidate = new ImportedSlider { BpmMultiplier = draft.BpmMultiplier, Id = draft.Id, TimeMs = draft.TimeMs, X = draft.X, Y = draft.Y, SpanCount = draft.SpanCount, SliderVelocityMultiplier = draft.SliderVelocityMultiplier };
        candidate.ControlPoints.AddRange(draft.ControlPoints);
        if (osuDraftPointer is { } p && candidate.ControlPoints[^1] != new SliderPathPoint(p.X, p.Y))
            candidate.ControlPoints.Add(new(p.X, p.Y));
        candidate.PathType = OsuPlacementPathType(candidate.ControlPoints.Count);
        if (candidate.ControlPoints.Count >= 2) OsuRecalculateLength(candidate);
        osuDraftPath = candidate.ControlPoints.Count >= 2 ? ImportedSliderConverter.Path(candidate) : [];
        osuDraftStrokePath = osuDraftPath.Select(p => new System.Numerics.Vector2((float)p.X, (float)p.GeometryY)).ToArray();
        return osuDraftCandidate = candidate;
    }

    private void DrawOsuPlacementCircle(ICanvas c)
    {
        if (tool is Tool.Fruit or Tool.Slider && osuDraftSlider is null
            && plot.Contains(mouseX, mouseY) && drag == DragKind.None)
        {
            var point = OsuInputPoint(mouseX, mouseY, useDistance: true, useObjects: true);
            var at = OsuCanvasScreen(point.X, point.Y);
            var style = OsuPlacementStyle(OsuPlacementTime);
            var origin = at;
            if (CanvasRandomizer is { Active: true } && placementGhost is { } randomized && Math.Abs(randomized.X - point.X) > .5)
                at = OsuCanvasScreen(randomized.X, point.Y);
            DrawOsuCircle(c, at.X, at.Y,
                (float)OsuCanvasRadius * OsuCanvasBounds.Width / 256, style.Colour, style.Number,
                prefix: tool == Tool.Slider ? "sliderstartcircle" : "hitcircle",
                label: style.Number.ToString(CultureInfo.InvariantCulture));
            if (origin != at) DrawBeatmapOrigin(c, new(origin, at, 1, true));
        }
    }

    private void DrawOsuCanvasControls(ICanvas c)
    {
        foreach (var slider in Document.ImportedSliders)
        {
            if (!IsObjectSelected(slider.Id)) continue;
            var geometry = OsuControlGeometry(slider);
            for (int i = 0; i < geometry.ControlPoints.Count; i++)
            {
                var p = geometry.ControlPoints[i]; var at = OsuCanvasScreen(p.X, p.GeometryY);
                if (i > 0) { var a = geometry.ControlPoints[i - 1]; var before = OsuCanvasScreen(a.X, a.GeometryY); c.Line(before.X, before.Y, at.X, at.Y, 0xFFFFFF, .5f, .9f); }
                bool active = osuControlSlider == slider.Id && osuSelectedControl == i;
                bool separator = i > 0 && geometry.ControlPoints[i] == geometry.ControlPoints[i - 1]
                    || i + 1 < geometry.ControlPoints.Count && geometry.ControlPoints[i] == geometry.ControlPoints[i + 1];
                DrawOsuControlPoint(c, at.X, at.Y, separator, active);
            }
        }
        if (osuDraftSlider is { } draft)
        {
            EnsureOsuDraftGeometry();
            float radius = (float)OsuCanvasRadius * OsuCanvasBounds.Width / 512;
            var origin = OsuCanvasScreen(0, 0);
            var style = OsuPlacementStyle(draft.TimeMs);
            c.SliderBody(osuDraftStrokePath, origin.X, origin.Y, OsuCanvasBounds.Width / 512, (float)OsuCanvasRadius * 2,
                (skin ?? defaultSkin)?.SliderBorderColour ?? 0xFFFFFF,
                style.Colour, 1);
            if (osuDraftPath.Count > 1)
            {
                var tail = osuDraftPath[^1];
                var tailScreen = OsuCanvasScreen(tail.X, tail.GeometryY);
                DrawOsuCircle(c, tailScreen.X, tailScreen.Y, radius * 2, style.Colour, prefix: "sliderendcircle");
            }
            var head = OsuCanvasScreen(draft.X, draft.Y);
            DrawOsuCircle(c, head.X, head.Y, radius * 2, style.Colour, style.Number, "sliderstartcircle",
                label: style.Number.ToString(CultureInfo.InvariantCulture));
            (float X, float Y)? previous = null;
            for (int i = 0; i < draft.ControlPoints.Count; i++)
            {
                var p = draft.ControlPoints[i];
                var at = OsuCanvasScreen(p.X, p.GeometryY);
                if (previous is { } before) c.Line(before.X, before.Y, at.X, at.Y, 0xFFFFFF, .5f, .9f);
                bool separator = i > 0 && p == draft.ControlPoints[i - 1]
                    || i + 1 < draft.ControlPoints.Count && p == draft.ControlPoints[i + 1];
                DrawOsuControlPoint(c, at.X, at.Y, separator, false);
                previous = at;
            }
            if (previous is { } last && osuDraftPointer is { } pointer)
            {
                var at = OsuCanvasScreen(pointer.X, pointer.Y);
                c.Line(last.X, last.Y, at.X, at.Y, 0xFFFFFF, .5f, .9f);
                if (draft.ControlPoints.Count == 0 || draft.ControlPoints[^1] != new SliderPathPoint(pointer.X, pointer.Y))
                    DrawOsuControlPoint(c, at.X, at.Y, false, false);
            }
        }
    }
    private void DrawOsuCanvasGrid(ICanvas c)
    {
        var field = OsuCanvasBounds;
        var viewport = CanvasRenderBounds;
        float left = Math.Max(field.X, viewport.X), top = Math.Max(field.Y, viewport.Y);
        var bounds = new Rect(left, top, Math.Min(field.Right, viewport.Right) - left,
            Math.Min(field.Bottom, viewport.Bottom) - top);
        float spacing = gridSize * field.Width / 512;
        if (spacing < 1 || bounds.Width <= 0 || bounds.Height <= 0) return;
        c.Clip(bounds);
        int firstX = (int)Math.Ceiling((bounds.X - field.X) / spacing), lastX = (int)Math.Floor((bounds.Right - field.X) / spacing);
        int firstY = (int)Math.Ceiling((bounds.Y - field.Y) / spacing), lastY = (int)Math.Floor((bounds.Bottom - field.Y) / spacing);
        for (int i = firstX; i <= lastX; i++)
        {
            float x = field.X + i * spacing;
            c.Line(x, bounds.Y, x, bounds.Bottom, 0xFFFFFF, .5f, .15f);
        }
        for (int i = firstY; i <= lastY; i++)
        {
            float y = field.Y + i * spacing;
            c.Line(bounds.X, y, bounds.Right, y, 0xFFFFFF, .5f, .15f);
        }
        c.Unclip();
    }
    private static void DrawOsuControlPoint(ICanvas c, float x, float y, bool separator, bool active)
    {
        var bounds = new Rect(x - 2, y - 2, 4, 4);
        c.Fill(bounds, separator ? 0xE00000u : active ? 0xFFFFFFu : 0xB8B8B8u);
        c.Stroke(bounds, 0x303030, .5f);
    }
    private void DrawOsuCircle(ICanvas c, float x, float y, float diameter, uint colour,
        int? number = null, string prefix = "hitcircle", float opacity = 1, string? label = null)
    {
        if (opacity <= 0) return;
        // Slider bodies expose 118 pixels of the legacy 128-pixel circle reference.
        diameter *= 118f / 128;
        if ((skin ?? defaultSkin) is { } provider)
        {
            CatchSkin.DrawTimelineCircle(c, provider, x, y, diameter, colour, number, prefix, opacity);
            return;
        }
        c.Circle(x, y, diameter / 2, colour, opacity: opacity);
        c.Circle(x, y, diameter / 2, 0xFFFFFF, false, 1.5f, opacity);
        if (number is not null && label is not null)
        {
            float size = 13 * diameter / 38;
            c.TextOpacity(label, x - c.MeasureText(label, size) / 2, y - size * .6f, size, 0xFFFFFF, diameter, false, opacity);
        }
    }
    private void DrawOsuSpinner(ICanvas c, OsuCanvasObject o, float opacity, double now)
    {
        if (opacity <= 0) return;
        var field = OsuCanvasBounds; var at = OsuCanvasScreen(256, 192); float scale = field.Width / 512;
        if ((skin ?? defaultSkin)?.DrawSpinner(c, at.X, at.Y, scale, now - o.Start, o.End - o.Start, opacity) == true) return;
        float progress = (float)Math.Clamp((now - o.Start) / Math.Max(1, o.End - o.Start), 0, 1);
        uint channel = (uint)Math.Clamp(Math.Round(255 * (1 - progress)), 0, 255);
        c.Circle(at.X, at.Y, 12 * scale, 0xFF0000 | channel << 8 | channel, opacity: opacity);
        c.Circle(at.X, at.Y, 195 * (1.1625f - 1.1f * progress) * scale, 0xFFFFFF, false, 2 * scale, opacity);
    }
}
