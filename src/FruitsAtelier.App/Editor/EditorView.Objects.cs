using L = FruitsAtelier.Localization.Strings;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private void DrawCatchObject(ICanvas c, ConvertedCatchObject item, float x, float y, float fieldWidth, float opacity = 1, double? circleSize = null, IReadOnlySet<(Guid SourceId, int EventIndex)>? hyperStarts = null, bool animated = false, bool caught = false, uint? colourOverride = null, int? skinIndexOverride = null, double? presentationTime = null, double? approachRate = null)
    {
        var visual = animated ? CatchObjectVisual.At(item, presentationTime ?? LazerPresentationTime, approachRate ?? PreviewApproachRate, caught) : new CatchObjectVisual(0, 1);
        DrawFruit(c, skin, item, x, y, fieldWidth, opacity, circleSize ?? Document.CircleSize, visual,
            colourOverride ?? ObjectColour(item), skin is null ? 0 : skinIndexOverride ?? skinIndices.GetValueOrDefault(item.SourceId),
            (hyperStarts ?? hyperdashObjects).Contains((item.SourceId, item.EventIndex)));
    }

    private static void DrawFruit(ICanvas c, CatchSkin? skin, ConvertedCatchObject item, float x, float y,
        float fieldWidth, float opacity, double cs, CatchObjectVisual visual, uint colour, int skinIndex, bool hyper)
    {
        float scale = fieldWidth / 512;
        float diameter = CatchSize.FruitDiameter(cs) * scale * visual.Scale;
        uint hyperColour = skin?.HyperDashFruitColour ?? 0xFF0000;
        if (skin?.Draw(c, SkinObjectKind(item.Kind), skinIndex, x, y, diameter, colour, opacity, visual.Rotation, hyper ? hyperColour : null) == true) return;
        float radius = (item.Kind switch { CatchObjectKind.Droplet => CatchSize.DefaultDropletRadius(cs), CatchObjectKind.TinyDroplet => CatchSize.DefaultTinyDropletRadius(cs), CatchObjectKind.Banana => CatchSize.BananaRadius(cs), _ => CatchSize.FruitRadius(cs) }) * scale;
        radius *= visual.Scale;
        if (hyper) c.Circle(x, y, radius * 1.2f, hyperColour, opacity: opacity * .7f);
        c.Circle(x, y, radius, item.Kind == CatchObjectKind.Banana ? colour : BrightFallbackColour(colour), opacity: opacity);
    }

    private static uint BrightFallbackColour(uint colour)
    {
        static uint Channel(uint value) => (value * 2 + 255 * 3) / 5;
        return Channel((colour >> 16) & 0xFF) << 16
            | Channel((colour >> 8) & 0xFF) << 8
            | Channel(colour & 0xFF);
    }

    private static CatchSkinObject SkinObjectKind(CatchObjectKind kind) => kind switch
    {
        CatchObjectKind.Droplet => CatchSkinObject.Droplet,
        CatchObjectKind.TinyDroplet => CatchSkinObject.TinyDroplet,
        CatchObjectKind.Banana => CatchSkinObject.Banana,
        _ => CatchSkinObject.Fruit
    };

    private float ObjectRadius(CatchObjectKind kind) => kind switch
    {
        CatchObjectKind.Droplet => CatchSize.DefaultDropletRadius(Document.CircleSize),
        CatchObjectKind.TinyDroplet => CatchSize.DefaultTinyDropletRadius(Document.CircleSize),
        CatchObjectKind.Banana => CatchSize.BananaRadius(Document.CircleSize),
        _ => CatchSize.FruitRadius(Document.CircleSize)
    };

    private ConvertedCatchObject? HitCatchObject(float x, float y, Guid? sourceId = null, bool includeLockedDroplets = false)
    {
        EnsureConversion();
        RefreshBeatmapCanvas();
        if (IsLazerEditing) EnsureLazerCanvasVisuals();
        ConvertedCatchObject? closest = null;
        double distance = double.PositiveInfinity;
        double pointerTime = IsLazerEditing ? Transform.ToMap(x, y).TimeMs : viewStart + (plot.Bottom - y) / pixelsPerMs;
        double timeRadius = Math.Max(7, CatchSize.FruitDiameter(Document.CircleSize) * CanvasObjectWidth / 512) / pixelsPerMs;
        foreach (var item in ObjectsInTimeRange(pointerTime - timeRadius, pointerTime + timeRadius))
        {
            if (!CanSelectSlider(item.SourceId)) continue;
            if (IsLazerEditing && LazerCanvasObjectOpacity(item) <= .001f) continue;
            if (!includeLockedDroplets && !CanSelectCatchObject(item)) continue;
            if (sourceId is { } id && item.SourceId != id) continue;
            var point = new MapPoint(item.TimeMs, item.X);
            if (beatmapOriginals.TryGetValue((item.SourceId, item.EventIndex), out var original))
            {
                var at = Screen(new(original.TimeMs, original.X));
                if (Distance(x, y, at.X, at.Y) <= OriginHitRadius && Math.Abs(x - at.X) < Math.Abs(x - Screen(point).X))
                    point = new(original.TimeMs, original.X);
            }
            double candidateDistance = PointerDistance(point, x, y);
            var p = Screen(point);
            float scale = CanvasObjectWidth / 512;
            var bounds = skin?.Bounds(SkinObjectKind(item.Kind), skinIndices.GetValueOrDefault(item.SourceId),
                p.X, p.Y, CatchSize.FruitDiameter(Document.CircleSize) * scale);
            bool hit = bounds is { } b
                ? Math.Abs(x - p.X) <= Math.Max(7, b.Width / 2) && Math.Abs(y - p.Y) <= Math.Max(7, b.Height / 2)
                : Near(point, x, y, Math.Max(7, ObjectRadius(item.Kind) * scale));
            if (!hit) continue;
            // Later stream fruits are drawn over earlier ones, so their whole visible sprite wins an overlap.
            bool frontStreamFruit = closest is { } previous && previous.SourceId == item.SourceId
                && item.TimeMs > previous.TimeMs && item.Kind == CatchObjectKind.Fruit
                && Document.Tracks.Any(track => track.Id == item.SourceId && track.StreamSnapDivisor is not null);
            if (candidateDistance < distance || frontStreamFruit)
            { closest = original ?? item; distance = candidateDistance; }
        }
        return closest;
    }

    // Conversion output is time-sorted; work scales with the visible time window.
    private IEnumerable<ConvertedCatchObject> ObjectsInTimeRange(double start, double end, bool authored = false)
    {
        var objects = authored ? AuthoredObjects : playableObjects;
        int low = 0, high = objects.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (objects[middle].TimeMs < start) low = middle + 1;
            else high = middle;
        }
        for (int i = low; i < objects.Count && objects[i].TimeMs <= end; i++) yield return objects[i];
    }

    private bool SegmentNearPointer(CurveTrack track, int segment, float y)
    {
        float a = Screen(Point(track.Nodes[segment])).Y, b = Screen(Point(track.Nodes[segment + 1])).Y;
        return y >= Math.Min(a, b) - 6 && y <= Math.Max(a, b) + 6;
    }

    private Guid HitTrackPath(float x, float y)
    {
        if (!showTargets) return Guid.Empty;
        foreach (var track in Document.Tracks.AsEnumerable().Reverse())
        {
            if (!CanSelectCollaborationObject(track.Id)) continue;
            foreach (var node in track.Nodes)
                if (Near(Point(node), x, y, 9)) return track.Id;
            for (int segment = 0; segment < track.Nodes.Count - 1; segment++)
            {
                if (!SegmentNearPointer(track, segment, y)) continue;
                var previous = Screen(CurveMath.Evaluate(track, segment, 0));
                for (int sample = 1; sample <= 64; sample++)
                {
                    var point = Screen(CurveMath.Evaluate(track, segment, sample / 64.0));
                    if (SegmentDistance(x, y, previous.X, previous.Y, point.X, point.Y) < 6) return track.Id;
                    previous = point;
                }
            }
        }
        return Guid.Empty;
    }

    private Rect BananaRectangle(BananaShower shower)
    {
        float startY = Screen(new(shower.TimeMs, 256)).Y;
        float endY = Screen(new(shower.EndTimeMs, 256)).Y;
        return new(Playfield.X, Math.Min(startY, endY), Playfield.Width, Math.Max(1, Math.Abs(startY - endY)));
    }

    private BananaShower? HitBananaRectangle(float x, float y)
        => Document.BananaShowers.AsEnumerable().Reverse()
            .FirstOrDefault(shower => shower.Id != draftBanana && CanSelectCollaborationObject(shower.Id) && BananaRectangle(shower).Contains(x, y));

    private bool TryBeginBananaBoundaryDrag(float x, float y)
    {
        if (draftBanana != Guid.Empty || notesLocked || x < Playfield.X - 10 || x > Playfield.Right + 10) return false;
        var shower = objectSelection.Count == 1 ? SelectedBananaShower : null;
        if (shower is null && tool == Tool.Select && objectSelection.Count <= 1)
            shower = Document.BananaShowers.AsEnumerable().Reverse().FirstOrDefault(item =>
                CanSelectCollaborationObject(item.Id) && (MathF.Abs(y - Screen(new(item.TimeMs, 256)).Y) <= 10
                    || MathF.Abs(y - Screen(new(item.EndTimeMs, 256)).Y) <= 10));
        if (shower is null || !CanSelectCollaborationObject(shower.Id)) return false;
        float startY = Screen(new(shower.TimeMs, 256)).Y;
        float endY = Screen(new(shower.EndTimeMs, 256)).Y;
        DragKind kind;
        double boundary;
        if (MathF.Abs(y - endY) <= 10)
        { kind = DragKind.BananaEnd; boundary = shower.EndTimeMs; }
        else if (MathF.Abs(y - startY) <= 10)
        { kind = DragKind.BananaStart; boundary = shower.TimeMs; }
        else return false;

        SelectObjects([shower.Id], shower.Id);
        history.Begin(L.Get("editor.command.resizeBanana"));
        objectDragStart = Document.DeepClone();
        objectDragPrepared = true;
        drag = kind;
        BeginPointerDrag(x, y);
        dragOffset = Transform.ToMap(x, y) - new MapPoint(boundary, 256);
        return true;
    }

    private void MoveBananaBoundary(float x, float y, bool shift)
    {
        if (objectDragStart is null || SelectedBananaShower is not { } target) return;
        var source = objectDragStart.BananaShowers.Single(item => item.Id == target.Id);
        double rawTime = (Transform.ToMap(x, y) - dragOffset).TimeMs;
        double time = snap && !shift ? SnapTiming().Snap(rawTime, divisor) : rawTime;
        if (drag == DragKind.BananaStart)
            target.TimeMs = Math.Clamp(time, 0, Math.Max(0, source.EndTimeMs - 0.001));
        else
        {
            target.EndTimeMs = Math.Clamp(time, Math.Min(EditableDurationMs, source.TimeMs + 0.001), EditableDurationMs);
            Document.DurationMs = Math.Max(Document.DurationMs, target.EndTimeMs);
        }
        StatusMessage = L.Get("editor.status.bananaRange", Time(target.TimeMs), Time(target.EndTimeMs));
    }

    private bool objectDragTimeline;
    private double objectDragTimelineScale;
    private double objectDragFollowTime;
    private void BeginObjectDrag(float x, float y, bool timeline = false, bool scaleSelection = false)
    {
        if (notesLocked) return;
        if (objectSelection.Count == 0) return;
        EnsureConversion();
        objectDragEventMinX = double.PositiveInfinity;
        BeginObjectDragSnap();
        objectDragEventMaxX = double.NegativeInfinity;
        foreach (var item in conversion!.Objects)
        {
            if (!objectSelection.Contains(item.SourceId)
                || item.Kind is not (CatchObjectKind.Fruit or CatchObjectKind.Droplet or CatchObjectKind.TinyDroplet)) continue;
            objectDragEventMinX = Math.Min(objectDragEventMinX, item.X);
            objectDragEventMaxX = Math.Max(objectDragEventMaxX, item.X);
        }
        if (SelectedDistanceObject() is { } selectedChild
            && (!selectedChild.IsStandalone || Document.Tracks.Any(track => track.Id == selectedChild.SourceId && track.StreamSnapDivisor is not null)))
        { distanceObject = null; soundEdge = null; }
        pendingStreamChildSelection = null;
        bool movesOneFruit = objectSelection.Count == 1 && Document.Fruits.Any(item => objectSelection.Contains(item.Id));
        selectionScaleSide = 0;
        history.Begin(L.Get(scaleSelection ? "editor.command.scaleObjects" : movesOneFruit ? "editor.command.moveFruit" : "editor.command.moveObjects"));
        objectDragStart = Document.DeepClone();
        objectDragPrepared = false;
        objectDragTimeline = timeline;
        objectDragTimelineScale = objectTimelineScale;
        objectDragFollowTime = 0;
        timelineEdgeScrollTimestamp = timeProvider.GetTimestamp();
        drag = DragKind.Objects;
        BeginPointerDrag(x, y);
        if (multiview is { } state && !timeline && !scaleSelection)
        {
            state.Grab = state.Active.Transform.ToMap(x, y);
            state.DragNotes = playableObjects;
        }
    }

    private (DtbGrid Source, DtbGrid Target)[] dragGrids = [];
    private Dictionary<Guid, Fruit> dragFruits = [];
    private Dictionary<Guid, CurveTrack> dragTracks = [];
    private Dictionary<Guid, BananaShower> dragBananas = [];
    private double objectDragEventMinX, objectDragEventMaxX;
    private bool PrepareObjectDrag()
    {
        if (objectDragStart is null) return false;
        if (!objectDragPrepared)
        {
            try
            {
                if (selectionScaleSide != 0)
                    foreach (var track in Document.Tracks.Where(t => objectSelection.Contains(t.Id)))
                        for (int i = track.Nodes.Count - 2; i >= 0; i--)
                            if (track.Nodes[i].OutgoingCurve?.Kind == ControlCurveKind.CircularArc) ControlCurveEditing.ConvertToPen(track, i);
                objectDragStart = Document.DeepClone();
                selectionScaleMaximum = double.PositiveInfinity;
                if (selectionScaleSide != 0)
                    foreach (var track in objectDragStart.Tracks.Where(t => objectSelection.Contains(t.Id)))
                    {
                        // Stack widths and event adjustments have stored 512-unit limits, unlike curve controls.
                        var extents = (track.Stack?.Points.Select(p => p.Distance) ?? [])
                            .Concat(track.Stack?.FruitAdjustments.Select(p => Math.Abs(p.Offset)) ?? [])
                            .Concat(track.DropletRandomization?.Adjustments.Select(p => Math.Abs(p.Offset)) ?? []);
                        foreach (double extent in extents)
                            if (extent > 0) selectionScaleMaximum = Math.Min(selectionScaleMaximum, 512 / extent);
                    }
                dragGrids = [];
                if (Document.DtbGrids.Count > 0)
                {
                    var groups = Document.Fruits.Where(f => objectSelection.Contains(f.Id)).Select(f => f.Dtb?.Group).ToHashSet();
                    dragGrids = objectDragStart.DtbGrids.Zip(Document.DtbGrids).Where(p => groups.Contains(p.First.Group)).ToArray();
                }
                dragFruits = Document.Fruits.ToDictionary(item => item.Id);
                dragTracks = Document.Tracks.ToDictionary(item => item.Id);
                dragBananas = Document.BananaShowers.ToDictionary(item => item.Id);
                objectDragPrepared = true;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException)
            {
                history.Cancel();
                objectDragStart = null;
                EndObjectDragSnap();
                drag = DragKind.None;
                StatusMessage = error.Message;
                return false;
            }
        }
        return true;
    }

    private void MoveSelectedObjects(float x, float y, bool shift)
    {
        if (!PrepareObjectDrag()) return;
        var startPointer = Transform.ToMap(dragStartX, dragStartY);
        var pointer = Transform.ToMap(x, y);
        double deltaTime = objectDragTimeline ? (x - dragStartX) / objectDragTimelineScale : pointer.TimeMs - startPointer.TimeMs;
        deltaTime += objectDragFollowTime;
        double deltaX = objectDragTimeline ? 0 : pointer.X - startPointer.X;
        double minTime = double.PositiveInfinity, maxTime = double.NegativeInfinity;
        double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;

        foreach (var fruit in objectDragStart!.Fruits.Where(item => objectSelection.Contains(item.Id)))
        {
            IncludeTime(fruit.TimeMs);
            IncludeX(fruit.X);
        }
        foreach (var track in objectDragStart.Tracks.Where(item => objectSelection.Contains(item.Id)))
        {
            foreach (var node in track.Nodes) IncludeTime(node.TimeMs);
            if (track.Nodes.Count >= 2)
                IncludeTime(track.Nodes[0].TimeMs + (track.Nodes[^1].TimeMs - track.Nodes[0].TimeMs) * track.SpanCount);
        }
        foreach (var shower in objectDragStart.BananaShowers.Where(item => objectSelection.Contains(item.Id)))
        {
            IncludeTime(shower.TimeMs);
            IncludeTime(shower.EndTimeMs);
        }

        bool movesLegacy = false;
        foreach (var slider in objectDragStart.ImportedSliders.Where(item => objectSelection.Contains(item.Id)))
        {
            movesLegacy = true;
            IncludeX(slider.X);
            IncludeTime(slider.TimeMs);
            IncludeTime(ImportedSliderConverter.EndTimeMs(objectDragStart, slider));
        }

        foreach (var (grid, _) in dragGrids)
        {
            foreach (var f in grid.Hidden) { IncludeTime(f.TimeMs); IncludeX(f.X); }
            foreach (var cut in grid.Cuts)
                if (cut.BrushScale == 0) IncludeTime(cut.Path.Nodes[0].TimeMs);
        }
        bool ownSnap = objectSelection.Count == 1 && EndpointSnap(objectSelection.First()) is not null;
        if ((snap || ownSnap) && !(objectDragTimeline && shift && !ownSnap) && double.IsFinite(minTime) && Math.Abs(deltaTime) > .001)
            deltaTime = (ownSnap ? SnapSliderEndpoint(objectSelection.First(), minTime + deltaTime, false)
                : SnapTiming().Snap(minTime + deltaTime, divisor)) - minTime;
        if (double.IsFinite(minTime)) deltaTime = Math.Clamp(deltaTime, -minTime, EditableDurationMs - maxTime);
        else deltaTime = 0;
        double minDeltaX = ClampVisibleX(double.NegativeInfinity), maxDeltaX = ClampVisibleX(double.PositiveInfinity);
        double snappedDeltaX = deltaX;
        bool assistedSnapped = !objectDragTimeline && TrySnapDraggedObjects(deltaTime, deltaX, minDeltaX, maxDeltaX, out snappedDeltaX);
        if (assistedSnapped) deltaX = snappedDeltaX;
        else if (objectDragTimeline) deltaX = 0;
        else if (IsLazerEditing) deltaX = ClampVisibleX(deltaX);
        else if (double.IsFinite(minX)) deltaX = ClampVisibleX(SnapX(minX + deltaX) - minX);
        else if (objectDragStart.Tracks.FirstOrDefault(t => objectSelection.Contains(t.Id)) is { } firstTrack)
            deltaX = ClampVisibleX(SnapX(firstTrack.Nodes[0].X + deltaX) - firstTrack.Nodes[0].X);
        else deltaX = 0;

        if (movesLegacy)
        {
            // Legacy paths read back at integer coordinates. Move the entire selection by one shared offset.
            double min = Math.Ceiling(minDeltaX), max = Math.Floor(maxDeltaX);
            int offset = min <= max ? (int)Math.Clamp(Math.Round(deltaX, MidpointRounding.AwayFromZero), min, max) : 0;
            if (objectDragSnapPoint is { } guide) objectDragSnapPoint = guide with { X = guide.X + (offset - deltaX) };
            deltaX = offset;
        }

        foreach (var (source, target) in dragGrids)
            target.TransformFrom(source, t => t + deltaTime, v => v + deltaX);
        foreach (var source in objectDragStart.Fruits.Where(item => objectSelection.Contains(item.Id)))
        {
            var target = dragFruits[source.Id];
            target.TimeMs = source.TimeMs + deltaTime;
            target.X = source.X + deltaX;
        }
        foreach (var source in objectDragStart.Tracks.Where(item => objectSelection.Contains(item.Id)))
        {
            var target = dragTracks[source.Id];
            for (int i = 0; i < source.Nodes.Count; i++)
            {
                var sourceNode = source.Nodes[i];
                var targetNode = target.Nodes[i];
                targetNode.TimeMs = sourceNode.TimeMs + deltaTime;
                targetNode.X = sourceNode.X + deltaX;
            }
        }
        foreach (var source in objectDragStart.BananaShowers.Where(item => objectSelection.Contains(item.Id)))
        {
            var target = dragBananas[source.Id];
            target.TimeMs = source.TimeMs + deltaTime;
            target.EndTimeMs = source.EndTimeMs + deltaTime;
        }
        foreach (var source in objectDragStart.ImportedSliders.Where(item => objectSelection.Contains(item.Id)))
        {
            var target = Document.ImportedSliders.First(s => s.Id == source.Id);
            var moved = source.DeepClone();
            TransformLegacyObject(moved, deltaTime, deltaX);
            Document.ImportedSliders[Document.ImportedSliders.IndexOf(target)] = moved;
        }
        if (double.IsFinite(maxTime)) Document.DurationMs = Math.Max(Document.DurationMs, maxTime + deltaTime);
        StatusMessage = L.Get("editor.status.objectsMoved", objectSelection.Count, Number(deltaTime), Number(deltaX));

        void IncludeTime(double value) { minTime = Math.Min(minTime, value); maxTime = Math.Max(maxTime, value); }
        void IncludeX(double value) { minX = Math.Min(minX, value); maxX = Math.Max(maxX, value); }
        double ClampVisibleX(double value)
        {
            // Playable coordinates use float precision; authored fruits must also remain in bounds.
            double left = Math.Min(objectDragEventMinX, minX);
            double right = Math.Max(objectDragEventMaxX, maxX);
            return double.IsFinite(left) && double.IsFinite(right) && right - left <= 512
                ? Math.Clamp(value, -left, 512 - right) : 0;
        }
    }
}
