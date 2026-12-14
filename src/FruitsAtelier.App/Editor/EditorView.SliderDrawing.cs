using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    // Freehand only changes placement. Its completed curves expose ordinary Pen controls.
    internal bool FreehandPlacement { get; private set; }
    private static readonly SliderDrawingOptions DefaultDrawing = new();
    private SliderDrawingOptions DrawingOptions => EditingPreferences.SliderDrawing ?? DefaultDrawing;
    private bool FlowSnapActive => !altHeld && DrawingOptions.FlowSnap;
    private bool StraightPointPlacement => placementCtrl || altHeld && draftTrack != Guid.Empty && DrawingOptions.FlowSnap;
    private DistanceSnap.Reference[] drawingReferences = [];
    private Dictionary<Guid, CurveTrack>? drawingCurves;
    private HyperDashContext? drawingMovement;
    private double drawingFlowCutoff;
    private readonly List<MapPoint> strokePoints = [];
    private double strokeLastMove;
    private (float X, float Y)? strokeZoomPointer;
    private bool strokeSimplified;
    private bool DrawingStroke => strokePoints.Count > 0;
    private bool WaitingForStrokeHold => DrawingStroke && strokeZoomPointer is null && LibrarySettings.Freehand.Hold && !strokeSimplified;

    internal void SetDrawingOptions(SliderDrawingOptions options)
    {
        EditingPreferences.SliderDrawing = options.Validated();
        SaveMapEditingPreferences();
    }

    internal void SetFreehandPlacement()
    {
        if (drag != DragKind.None || draftTrack != Guid.Empty) return;
        SetSliderEditingMode(SliderEditingMode.PenTool);
        FreehandPlacement = !LegacyMode;
    }

    private HyperDashContext? FlowMovementAt(double time)
    {
        if (!DrawingOptions.IgnoreHyperJumps) return null;
        EnsureLazerGuideMovement(null);
        int index = GuideDepartureBefore(time);
        return index < 0 ? HyperDashCalculator.CreateContext(Document.CircleSize) : lazerGuideMovementContexts[index];
    }

    private void CaptureDrawingReferences(double startTime)
    {
        if (!DrawingOptions.FlowSnap) return;
        EnsureDistanceReferences();
        drawingReferences = distanceReferences;
        drawingCurves = DistanceCurves;
        drawingMovement = FlowMovementAt(startTime);
        drawingFlowCutoff = SnapTiming().OffsetBeats(startTime, DrawingOptions.SkipSliderBeats);
    }

    private (double? In, double? Out) DrawingSlopes(MapPoint head, MapPoint tail)
    {
        if (!FlowSnapActive || tail.TimeMs <= drawingFlowCutoff + 1e-7) return default;
        return SliderDrawing.Slopes(head, tail, drawingReferences, DrawingOptions.Direction, drawingCurves, drawingMovement);
    }

    private void ApplyDrawingAssist(CurveTrack track, double[]? offsets = null)
    {
        var options = DrawingOptions;
        if (track.Nodes.Count < 2 || offsets == null && !FlowSnapActive) return;
        var flow = DrawingSlopes(Point(track.Nodes[0]), Point(track.Nodes[^1]));
        if (!LegacyMode && offsets == null && flow == default)
        {
            // A simple Pen click creates a tangent along the chord. Keep a skipped segment linear.
            track.Nodes[0].OutgoingKind = CurveKind.Linear;
            track.Nodes[0].HandleOut = track.Nodes[1].HandleIn = default;
            return;
        }
        SliderDrawing.Apply(track, options, offsets, flow, preserveUnmatched: !DrawingStroke, smoothing: LibrarySettings.Freehand.Smoothing);
    }

    private void AssistPen(CurveTrack track, bool straight)
    {
        if (straight || DrawingStroke || !FlowSnapActive || track.Nodes.Count != 2) return;
        var a = track.Nodes[0]; var b = track.Nodes[1];
        var delta = Point(b) - Point(a);
        bool Shaped(MapPoint handle) => Math.Abs(handle.X - handle.TimeMs * delta.X / delta.TimeMs) > .01;
        ApplyDrawingAssist(track, Shaped(a.HandleOut) || Shaped(b.HandleIn) ? CurvePreset.Sample(track).Offsets : null);
    }

    private void StartStroke(float x, float y)
    {
        AddCurveAnchor(x, y);
        if (draftTrack == Guid.Empty) return;
        strokePoints.Add(Transform.ToMap(x, y));
        strokeZoomPointer = null;
        strokeLastMove = TestplayRealtime;
        strokeSimplified = false;
    }

    private void WheelStroke(float x, float y, float delta, bool shift, bool alt)
    {
        if (alt && shift) return;
        mouseX = x; mouseY = y;
        double previous = viewStart;
        if (IsLazerEditing) HandleLazerWheel(x, y, delta, false, shift, alt, false, true, false);
        else NavigateCanvas(y, delta, shift, alt);
        // Zoom changes the map point under the pointer. Wait for actual motion before resampling it.
        if (alt) strokeZoomPointer = (x, y);
        else if (!IsLazerEditing && viewStart != previous) ScrollStroke();
    }

    private void ScrollStroke()
    {
        strokeZoomPointer = null;
        MoveStroke(mouseX, mouseY, false);
    }

    private void SetDrawingControlKey(bool pressed)
    {
        if (placementCtrl == pressed) return;
        placementCtrl = pressed;
        RefreshFlowDraft();
    }

    private void RefreshFlowDraft()
    {
        if (draftTrack == Guid.Empty || !DrawingOptions.FlowSnap) return;
        // Legacy and Freehand store their preview on the draft even when the pointer stays still.
        if (DrawingStroke && SelectedTrack is { Nodes.Count: >= 2 } track) FitStroke(track);
        else if (LegacyMode && legacyPreviewValid && legacyPreviewVertices is { } vertices && SelectedTrack is { } legacy)
            ApplyLegacyPreview(legacy, vertices, false);
    }

    private void MoveStroke(float x, float y, bool release, bool modifierChanged = false)
    {
        if (SelectedTrack is not { Nodes.Count: > 0 } track) return;
        var raw = Transform.ToMap(x, y);
        var screen = strokeZoomPointer ?? Screen(strokePoints[^1]);
        double threshold = LibrarySettings.Freehand.Stabilization * .065;
        bool moved = Math.Abs(screen.X - x) + Math.Abs(screen.Y - y) > Math.Max(.1, threshold);
        if (!moved && (!release || strokeZoomPointer.HasValue))
        {
            if (modifierChanged && DrawingOptions.FlowSnap && track.Nodes.Count >= 2) FitStroke(track);
            return;
        }
        strokeZoomPointer = null;
        if (moved) { strokeLastMove = TestplayRealtime; strokeSimplified = false; }
        // Backtracking redraws the end of a stroke, never two X positions at the same time.
        while (strokePoints.Count > 1 && strokePoints[^1].TimeMs >= raw.TimeMs)
            strokePoints.RemoveAt(strokePoints.Count - 1);
        if (raw.TimeMs > strokePoints[0].TimeMs) strokePoints.Add(raw);
        var end = MapAt(x, y, true);
        var head = track.Nodes[0];
        if (strokePoints.Count < 2 || end.TimeMs - head.TimeMs < CurveMath.MinimumAnchorSpacingMs * (SliderDrawing.Count - 1))
        {
            track.Nodes.RemoveRange(1, track.Nodes.Count - 1);
            head.HandleOut = default;
            return;
        }
        if (track.Nodes.Count == 1) track.Nodes.Add(new());
        track.Nodes[^1].TimeMs = end.TimeMs;
        track.Nodes[^1].X = end.X;
        strokeSimplified = LibrarySettings.Freehand.Hold && TestplayRealtime - strokeLastMove >= 300;
        FitStroke(track);
    }

    private void FitStroke(CurveTrack track)
    {
        if (placementCtrl && DrawingOptions.FlowSnap)
        {
            track.Nodes.RemoveRange(1, track.Nodes.Count - 2);
            track.Nodes[0].OutgoingKind = CurveKind.Linear;
            track.Nodes[0].HandleOut = track.Nodes[1].HandleIn = default;
            return;
        }
        ApplyDrawingAssist(track, SliderDrawing.Stroke(strokePoints, LibrarySettings.Freehand, strokeSimplified));
    }

    private void UpdateStrokeHold()
    {
        if (!WaitingForStrokeHold || TestplayRealtime - strokeLastMove < 300) return;
        strokeSimplified = true;
        if (SelectedTrack is { Nodes.Count: >= 2 } track)
            FitStroke(track);
    }

    private void DrawDrawingGuides(ICanvas c)
    {
        if (draftTrack == Guid.Empty || !DrawingStroke && !FlowSnapActive || SelectedTrack is not { } draft) return;
        var curve = placementDraftTrack ?? draft;
        if (curve.Nodes.Count < 2) return;
        if (DrawingStroke && !showTargets) DrawStrokePath(c, curve, 0);
        if (!FlowSnapActive || placementCtrl) return;
        var head = Point(curve.Nodes[0]); var tail = Point(curve.Nodes[^1]);
        var slopes = DrawingSlopes(head, tail);
        if (slopes.In is double enter) Guide(head, enter, 1);
        if (slopes.Out is double exit) Guide(tail, exit, -1);
        void Guide(MapPoint point, double slope, double direction)
        {
            var a = Screen(point);
            var b = Screen(point + new MapPoint(1, slope) * ((tail.TimeMs - head.TimeMs) * .5 * direction));
            float dx = b.X - a.X, dy = b.Y - a.Y, length = MathF.Sqrt(dx * dx + dy * dy);
            if (!float.IsFinite(length) || length < 1) return;
            for (float i = 4; i < Math.Min(110, length); i += 8)
                c.Line(a.X + dx * i / length, a.Y + dy * i / length, a.X + dx * (i + 4) / length, a.Y + dy * (i + 4) / length, Gold, 1.5f);
        }
    }

    private void DrawStrokePath(ICanvas c, CurveTrack track, int start)
    {
        for (int segment = start; segment < track.Nodes.Count - 1; segment++)
        {
            var previous = Screen(Point(track.Nodes[segment]));
            uint colour = CurveMath.SegmentKind(track, segment) == CurveKind.Bezier ? Purple : Accent;
            int steps = Math.Max(8, 64 / (track.Nodes.Count - 1 - start));
            for (int i = 1; i <= steps; i++)
            {
                var current = Screen(CurveMath.Evaluate(track, segment, (double)i / steps));
                c.Line(previous.X, previous.Y, current.X, current.Y, colour, 2, .6f);
                previous = current;
            }
        }
    }
}
