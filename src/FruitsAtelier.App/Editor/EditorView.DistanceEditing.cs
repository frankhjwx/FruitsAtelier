using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private (Guid Source, int Event)? distanceObject;
    private ConvertedCatchObject? clickedCoordinate;
    private readonly List<Rect> distanceLabelBounds = [];
    public IReadOnlyList<Rect> DistanceLabelBounds => distanceLabelBounds;
    public Rect? PreviousDistanceFieldBounds { get; private set; }
    public Rect? NextDistanceFieldBounds { get; private set; }
    public Rect? XCoordinateFieldBounds { get; private set; }
    private Rect? XCoordinateRowBounds => MovementOverlayBounds is { } panel
        ? new(panel.X, panel.Y + 56 * MovementPanelScale, (MovementModeBounds?.X ?? panel.Right) - panel.X,
            panel.Height - 56 * MovementPanelScale) : null;

    private double BaseDistanceVelocity(double time) => DistanceSnap.BaseVelocity(Document, time, renderedTiming);
    private double? BaseDistanceRatio(ConvertedCatchObject from, ConvertedCatchObject to)
        => DistanceSnap.Ratio(new(from.TimeMs, from.X), new(to.TimeMs, to.X), BaseDistanceVelocity(from.TimeMs));

    private ConvertedCatchObject? SelectedDistanceObject()
    {
        if (distanceObject is not { } selected || draftTrack != Guid.Empty || draftBanana != Guid.Empty) return null;
        var ids = FlagTargets();
        if (ids.Length != 1 || ids[0] != selected.Source) return null;
        return conversion!.Objects.FirstOrDefault(o => o.SourceId == selected.Source && o.EventIndex == selected.Event);
    }

    // A slider fruit can supply the clicked X while the selection still spans the entire slider.
    private ConvertedCatchObject? DistanceReadoutObject() => SelectedDistanceObject()
        ?? (clickedCoordinate is { } clicked && (clicked.IsStandalone || clicked.Kind != CatchObjectKind.Fruit)
            && FlagTargets() is [var source] && source == clicked.SourceId ? clicked : null);

    private (ConvertedCatchObject? Previous, ConvertedCatchObject? Next) DistanceNeighbours(ConvertedCatchObject target, IReadOnlyList<ConvertedCatchObject>? objects = null)
    {
        objects ??= conversion!.Objects;
        EnsureMovementStates(objects, target.Kind == CatchObjectKind.TinyDroplet);
        int index = Array.FindIndex(movementIndices, i => objects[i].SourceId == target.SourceId && objects[i].EventIndex == target.EventIndex);
        if (index < 0) return (null, null);
        return (index > 0 ? objects[movementIndices[index - 1]] : null,
            index + 1 < movementIndices.Length ? objects[movementIndices[index + 1]] : null);
    }

    private ConvertedCatchObject? distanceEditTarget, distanceEditReference;
    private bool distanceDragging;
    private bool editingXCoordinate;
    private string DistanceEditLabel => L.Get(editingXCoordinate ? "coordinate.x" : "distance.previousField");
    private double distanceValue, distanceMaximum;
    public Rect? DistanceSliderBounds { get; private set; }
    private bool DistanceEditing => distanceEditTarget is not null;

    public bool EqualDistanceHighlighted => DistanceReadout.Previous is { } previous
        && DistanceReadout.Next is { } next && Math.Abs(previous - next) <= .0200000001;

    private void DrawDistanceFields(ICanvas c, Rect panel)
    {
        float scale = MovementPanelScale;
        DistanceSliderBounds = null;
        var target = PlacementGhostPoint() is null ? SelectedDistanceObject() : null;
        if (target is not null && IsReadOnlySlider(target.SourceId)) target = null;
        var previous = target is not null ? DistanceNeighbours(target).Previous : null;
        bool editable = target is not null && target.Kind != CatchObjectKind.TinyDroplet && previous is not null && DistanceReadout.Previous.HasValue && !notesLocked && drag == DragKind.None;
        NextDistanceFieldBounds = null;
        PreviousDistanceFieldBounds = editable ? new(panel.X, panel.Y, panel.Width, 56 * scale) : null;
        var coordinateInput = new Rect(panel.Right - 74 * scale, panel.Y + 58 * scale, 64 * scale, 20 * scale);
        XCoordinateFieldBounds = target is not null && !notesLocked && drag == DragKind.None
            ? editingXCoordinate ? coordinateInput : XCoordinateRowBounds : null;
        if (PlacementGhostPoint() is null && SelectedObjectGapMs is { } gap)
        {
            c.Text(L.Get("distance.selectionGap", gap), panel.X + 10 * scale, panel.Y + 60 * scale,
                MovementPanelFontSize * scale, Foreground, (MovementModeBounds?.X ?? panel.Right) - panel.X - 20 * scale);
        }
        else if (DistanceEditing && editingXCoordinate)
        {
            c.Text(L.Get("coordinate.x"), panel.X + 10 * scale, panel.Y + 60 * scale, MovementPanelFontSize * scale, Muted, panel.Width - 94 * scale);
            c.Fill(coordinateInput, Panel, 3 * scale);
            c.Stroke(coordinateInput, fieldError.Length > 0 ? Error : Accent, scale, 3 * scale);
            DrawInputText(c, new(coordinateInput.X + 5 * scale, coordinateInput.Y + 2 * scale, coordinateInput.Width - 10 * scale, 16 * scale), editBuffer, MovementPanelFontSize * scale, true, "distance");
        }
        else
        {
            double? coordinate = PlacementGhostPoint()?.X ?? target?.X
                ?? (clickedCoordinate is { } clicked && FlagTargets().Contains(clicked.SourceId) ? clicked.X : null);
            c.Text(L.Get("coordinate.readout", coordinate?.ToString("0", System.Globalization.CultureInfo.InvariantCulture) ?? "—"),
                panel.X + 10 * scale, panel.Y + 60 * scale, MovementPanelFontSize * scale, Muted, panel.Width - 20 * scale);
        }
        if (DistanceEditing && !editingXCoordinate)
        {
            var slider = new Rect(panel.X + 10 * scale, panel.Y + 36 * scale, panel.Width - 94 * scale, 20 * scale);
            var input = new Rect(panel.Right - 74 * scale, panel.Y + 36 * scale, 64 * scale, 20 * scale);
            DistanceSliderBounds = slider;
            PreviousDistanceFieldBounds = input;
            float y = slider.Y + 10 * scale;
            c.Line(slider.X, y, slider.Right, y, Grid, 4 * scale);
            float x = slider.X + (float)(distanceMaximum > 0 ? distanceValue / distanceMaximum : 0) * slider.Width;
            c.Line(slider.X, y, x, y, Accent, 4 * scale);
            c.Fill(new(x - 5 * scale, y - 7 * scale, 10 * scale, 14 * scale), Accent, 5 * scale);
            c.Fill(input, Panel, 3 * scale);
            c.Stroke(input, fieldError.Length > 0 ? Error : Accent, scale, 3 * scale);
            DrawInputText(c, new(input.X + 5 * scale, input.Y + 2 * scale, input.Width - 10 * scale, 16 * scale), editBuffer, MovementPanelFontSize * scale, true, "distance");
        }
        else
        {
            c.Text(L.Get("assist.previous", DistanceReadout.Previous is { } p ? L.Get("assist.ratio", p) : "—"), panel.X + 10 * scale, panel.Y + 38 * scale, MovementPanelFontSize * scale, EqualDistanceHighlighted ? Gold : Muted, panel.Width / 2 - 14 * scale);
            string next = L.Get("assist.next", DistanceReadout.Next is { } n ? L.Get("assist.ratio", n) : "—");
            float nextWidth = Math.Min(c.MeasureText(next, MovementPanelFontSize * scale), panel.Width / 2 - 14 * scale);
            c.Text(next, panel.Right - 10 * scale - nextWidth, panel.Y + 38 * scale, MovementPanelFontSize * scale, EqualDistanceHighlighted ? Gold : Muted, nextWidth);
        }
        if (DistanceEditing && fieldError.Length > 0)
        {
            c.Fill(new(panel.X, panel.Y - 30 * scale, panel.Width, 28 * scale), Panel, 4 * scale);
            c.Text(fieldError, panel.X + 6 * scale, panel.Y - 24 * scale, 11 * scale, Error, panel.Width - 12 * scale);
        }
    }

    private bool DistancePointerDown(float x, float y, int button, bool shift)
    {
        bool coordinateRowHit = XCoordinateRowBounds is { } row && row.Contains(x, y);
        bool coordinateHit = coordinateRowHit && XCoordinateFieldBounds.HasValue;
        if (DistanceEditing)
        {
            if (MovementOverlayBounds is { } panel && panel.Contains(x, y)
                && (editingXCoordinate ? coordinateRowHit : !coordinateRowHit))
            {
                if (button == 0 && DistanceSliderBounds is { } slider && slider.Contains(x, y))
                { distanceDragging = true; UpdateDistanceSlider(x, shift); }
                else if (button == 0 && textLayouts.ContainsKey("distance"))
                    FocusInput("distance", editBuffer, x);
                return true;
            }
            if (!FinishDistanceEdit(false)) return true;
        }
        if (button != 0 || !coordinateHit && (PreviousDistanceFieldBounds is not { } bounds || !bounds.Contains(x, y))) return coordinateRowHit;
        if (editField >= 0 && !CommitField()) return true;
        distanceEditTarget = SelectedDistanceObject();
        editingXCoordinate = coordinateHit;
        if (editingXCoordinate)
        {
            distanceEditReference = null;
            distanceValue = distanceEditTarget!.X;
        }
        else
        {
            distanceEditReference = DistanceNeighbours(distanceEditTarget!).Previous;
            distanceValue = DistanceReadout.Previous!.Value;
            double unit = (distanceEditTarget!.TimeMs - distanceEditReference!.TimeMs) * BaseDistanceVelocity(distanceEditReference.TimeMs);
            int direction = Math.Sign(distanceEditTarget.X - distanceEditReference.X);
            distanceMaximum = direction == 0 ? 0 : (direction > 0 ? 512 - distanceEditReference.X : distanceEditReference.X) / unit;
        }
        editBuffer = distanceValue.ToString(editingXCoordinate ? "0" : "0.00", System.Globalization.CultureInfo.InvariantCulture);
        replaceText = false; fieldError = "";
        textEditor.Field = "";
        textEditor.Focus("distance", editBuffer, editBuffer.Length);
        history.Begin(L.Get("editor.command.changeField", DistanceEditLabel));
        return true;
    }

    private void PreviewDistance(double value)
    {
        // Rebuild each preview from the original geometry and direction, including after passing through zero.
        history.Cancel();
        history.Begin(L.Get("editor.command.changeField", DistanceEditLabel));
        try
        {
            ApplyPositionPreview(value);
            distanceValue = value; fieldError = "";
        }
        catch (ArgumentException error)
        {
            history.Cancel();
            history.Begin(L.Get("editor.command.changeField", DistanceEditLabel));
            ApplyPositionPreview(distanceValue);
            fieldError = error.Message;
        }
    }

    private void UpdateDistanceSlider(float x, bool fine)
    {
        if (DistanceSliderBounds is not { } slider) return;
        int decimals = fine ? 2 : 1;
        double scale = fine ? 100 : 10;
        double value = Math.Min(Math.Floor(distanceMaximum * scale) / scale,
            Math.Round(Math.Clamp((x - slider.X) / slider.Width, 0, 1) * distanceMaximum, decimals, MidpointRounding.AwayFromZero));
        PreviewDistance(value);
        editBuffer = distanceValue.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        replaceText = true;
        textEditor.Focus("distance", editBuffer, editBuffer.Length);
    }

    private void PreviewDistanceText()
    {
        ResetTextCaret();
        var style = editingXCoordinate ? System.Globalization.NumberStyles.Integer : System.Globalization.NumberStyles.Float;
        if (double.TryParse(editBuffer, style, System.Globalization.CultureInfo.InvariantCulture, out double value) && double.IsFinite(value))
            PreviewDistance(value);
        else fieldError = L.Get("editor.error.finiteNumberRequired");
    }

    private bool FinishDistanceEdit(bool cancel)
    {
        if (!DistanceEditing) return true;
        if (!cancel && fieldError.Length > 0) return false;
        if (cancel)
        {
            history.Cancel();
            distanceObject = (distanceEditTarget!.SourceId, distanceEditTarget.EventIndex);
        }
        else
        {
            try
            {
                CommitContentHistory();
            }
            catch (InvalidOperationException error)
            {
                history.Cancel();
                distanceEditTarget = distanceEditReference = null;
                editingXCoordinate = false; distanceDragging = false;
                StatusMessage = fieldError = error.Message;
                return false;
            }
        }
        distanceEditTarget = distanceEditReference = null;
        editingXCoordinate = false;
        distanceDragging = false; fieldError = "";
        return true;
    }

    private bool DistanceKeyDown(int key, bool ctrl, bool shift)
    {
        if (!DistanceEditing) return false;
        if (ctrl && key == 90 && !shiftHeld)
        {
            bool changed = SelectedDistanceObject() is { } current && Math.Abs(current.X - distanceEditTarget!.X) > .00001;
            // Keep the last valid preview redoable; an untouched field must not undo earlier edits.
            fieldError = "";
            FinishDistanceEdit(!changed);
            if (changed) Undo();
        }
        else if (key == 27) FinishDistanceEdit(true);
        else if (key is 13 or 9) FinishDistanceEdit(false);
        else
        {
            if (InputKey("distance", ref editBuffer, key, ctrl, shift, 30, RequestPasteField))
            { replaceText = false; PreviewDistanceText(); }
        }
        return true;
    }

    private void DistanceTextInput(char value)
    {
        if (!(char.IsAsciiDigit(value) || value == '-' || !editingXCoordinate && value == '.')) return;
        string next = InsertInput("distance", editBuffer, value.ToString(), 30);
        int dot = next.IndexOf('.');
        if (dot >= 0 && next.Length - dot - 1 > 2) return;
        editBuffer = next; replaceText = false; PreviewDistanceText();
    }

    private void ApplyPositionPreview(double value)
    {
        var target = distanceEditTarget!;
        try
        {
            if (editingXCoordinate) DistanceSpacingEditing.ApplyX(Document, target, value, compensateTinyDroplets, editorConversionCache);
            else DistanceSpacingEditing.Apply(Document, target, distanceEditReference!, false, value, compensateTinyDroplets, editorConversionCache);
        }
        catch (InvalidOperationException error) { throw new ArgumentException(error.Message, error); }
        EnsureConversion();
        var updated = conversion!.Objects.FirstOrDefault(o => o.SourceId == target.SourceId && o.Kind == target.Kind && Math.Abs(o.TimeMs - target.TimeMs) < .001);
        if (updated is not null) distanceObject = (updated.SourceId, updated.EventIndex);
    }

    private void DrawSelectedDistanceTick(ICanvas c)
    {
        if (SelectedDistanceObject() is not { Kind: CatchObjectKind.Fruit or CatchObjectKind.Droplet or CatchObjectKind.TinyDroplet } tick
            || tick.IsStandalone && !Document.Tracks.Any(track => track.Id == tick.SourceId && track.StreamSnapDivisor is not null)) return;
        var p = Screen(new(tick.TimeMs, tick.X));
        float radius = Math.Max(6, ObjectRadius(tick.Kind) * CanvasObjectWidth / 512);
        c.Circle(p.X, p.Y, radius + 3, Accent, false, 2);
        c.Circle(p.X, p.Y, radius + 7, Foreground, false, 2.5f);
    }

    private sealed record DistanceLabel(double Time, float X, float Width, string Text);
    private readonly List<DistanceLabel> distanceLayout = [];
    private IReadOnlyList<ConvertedCatchObject>? distanceLayoutSource;
    private TimingMap.Lookup? distanceLayoutTiming;
    private IReadOnlyList<ConvertedCatchObject>? distanceLayoutAuthoredSource;
    private Dictionary<(Guid, int), ConvertedCatchObject> distanceLabelEvents = [];
    private double distanceLayoutScale, distanceLayoutWidth, distanceLayoutDpb, distanceLayoutTimeThreshold;
    private string distanceLayoutLanguage = "";
    private bool distanceLayoutIncludeTiny, distanceLayoutSpeed;
    private IReadOnlyList<BreakPeriod>? distanceLayoutBreaks;

    private void EnsureDistanceLabelEvents()
    {
        if (ReferenceEquals(distanceLayoutAuthoredSource, conversion!.Objects)) return;
        // Playable events can change order after rounding. Both canvases measure the authored pair by identity.
        distanceLabelEvents = conversion.Objects.ToDictionary(o => (o.SourceId, o.EventIndex));
        distanceLayoutAuthoredSource = conversion.Objects;
        distanceLayoutSource = null;
    }

    private double? MovementLabelValue(ConvertedCatchObject from, ConvertedCatchObject to)
    {
        if (CanvasRandomizer is { Active: true })
            return !UsesSpeedDistanceSnap ? BaseDistanceRatio(from, to)
                : to.TimeMs > from.TimeMs ? Math.Abs(to.X - from.X) / (to.TimeMs - from.TimeMs) : null;
        if (!UsesSpeedDistanceSnap && placementGhost is { } ghost && placementMovementObjects is not null)
        {
            if ((to.SourceId, to.EventIndex) == (ghost.SourceId, ghost.EventIndex)) return placementDistances.Previous;
            if ((from.SourceId, from.EventIndex) == (ghost.SourceId, ghost.EventIndex)) return placementDistances.Next;
        }
        from = distanceLabelEvents.GetValueOrDefault((from.SourceId, from.EventIndex), from);
        to = distanceLabelEvents.GetValueOrDefault((to.SourceId, to.EventIndex), to);
        if (!UsesSpeedDistanceSnap) return BaseDistanceRatio(from, to);
        return to.TimeMs > from.TimeMs ? Math.Abs(to.X - from.X) / (to.TimeMs - from.TimeMs) : null;
    }

    private void EnsureDistanceLabelLayout(ICanvas c, IReadOnlyList<ConvertedCatchObject> objects)
    {
        EnsureDistanceLabelEvents();
        var movementBreaks = MovementBreakPeriods();
        if (ReferenceEquals(distanceLayoutSource, objects)
            && ReferenceEquals(distanceLayoutTiming, renderedTiming)
            && distanceLayoutScale == pixelsPerMs && distanceLayoutWidth == Playfield.Width
            && distanceLayoutDpb == Document.DistancePerBeat && distanceLayoutLanguage == L.Language
            && distanceLayoutTimeThreshold == LibrarySettings.MovementLabelTimeThresholdMs
            && distanceLayoutIncludeTiny == movementIncludeTinyDroplets && distanceLayoutSpeed == UsesSpeedDistanceSnap
            && ReferenceEquals(distanceLayoutBreaks, movementBreaks)) return;
        distanceLayoutBreaks = movementBreaks;
        distanceLayoutSource = objects; distanceLayoutTiming = renderedTiming;
        distanceLayoutScale = pixelsPerMs; distanceLayoutWidth = Playfield.Width;
        distanceLayoutDpb = Document.DistancePerBeat; distanceLayoutLanguage = L.Language;
        distanceLayoutTimeThreshold = LibrarySettings.MovementLabelTimeThresholdMs;
        distanceLayoutIncludeTiny = movementIncludeTinyDroplets;
        distanceLayoutSpeed = UsesSpeedDistanceSnap;
        BuildDistanceLabels(c, Document, objects, movementIndices, movementBreaks, Playfield.Width, pixelsPerMs,
            distanceLayout, MovementLabelValue);
    }

    private void BuildDistanceLabels(ICanvas c, MapDocument map, IReadOnlyList<ConvertedCatchObject> objects,
        int[] movementIndices, IReadOnlyList<BreakPeriod> movementBreaks, float fieldWidth, double scale,
        List<DistanceLabel> labels, Func<ConvertedCatchObject, ConvertedCatchObject, double?> value)
    {
        labels.Clear();
        var nearby = new List<DistanceLabel>();
        // Choose labels in map order, including offscreen predecessors, so scrolling cannot change priority.
        for (int i = 1; i < movementIndices.Length; i++)
        {
            var from = objects[movementIndices[i - 1]];
            var to = objects[movementIndices[i]];
            if (to.TimeMs - from.TimeMs <= LibrarySettings.MovementLabelTimeThresholdMs
                || map.BananaShowers.Any(s => s.TimeMs <= to.TimeMs && s.EndTimeMs >= from.TimeMs)
                || movementBreaks.Any(period => period.StartMs <= to.TimeMs && period.EndMs >= from.TimeMs)) continue;
            if (value(from, to) is not { } ratio) continue;
            string text = L.Get(UsesSpeedDistanceSnap ? "ds.lazerSpeed" : "assist.ratio", ratio);
            var label = new DistanceLabel((from.TimeMs + to.TimeMs) / 2,
                (float)((from.X + to.X) / 2 / 512 * fieldWidth) + 8, c.MeasureText(text, 11) + 8, text);
            nearby.RemoveAll(other => (label.Time - other.Time) * scale > 21);
            if (nearby.Any(other => label.X <= other.X + other.Width + 3 && label.X + label.Width >= other.X - 3)) continue;
            nearby.Add(label);
            labels.Add(label);
        }
    }

    private void DrawMovementDistanceLabels(ICanvas c)
    {
        if (!movementAnalysis) return;
        var objects = placementMovementObjects ?? playableObjects;
        EnsureMovementStates(objects, movementIncludeTinyDroplets);
        EnsureDistanceLabelLayout(c, objects);
        var occupied = new List<Rect>();
        if (PlacementGhostPoint() is not null || FlagTargets().Length == 1)
        {
            if (MovementPanelBounds() is { } panel) occupied.Add(panel);
        }
        foreach (var shower in Document.BananaShowers) occupied.Add(BananaRectangle(shower));
        DrawDistanceLabels(c, distanceLayout, Transform, EditingPlot, occupied);
    }

    private void DrawReferenceLabels(ICanvas c, MultiScene scene, TimelineTransform transform, Rect area)
    {
        var key = ((float)transform.Width, transform.PixelsPerMs, LibrarySettings.MovementLabelTimeThresholdMs,
            UsesSpeedDistanceSnap, L.Language);
        if (scene.LabelKey != key)
        {
            scene.Events ??= scene.Conversion.Objects.ToDictionary(o => (o.SourceId, o.EventIndex));
            BuildDistanceLabels(c, scene.Snapshot, scene.Notes, scene.Movement!.Indices, scene.Breaks,
                (float)transform.Width, transform.PixelsPerMs, scene.Labels, LabelValue);
            scene.LabelKey = key;
        }
        DrawDistanceLabels(c, scene.Labels, transform, area);

        double? LabelValue(ConvertedCatchObject from, ConvertedCatchObject to)
        {
            if (scene.Snapshot.BeatmapRandomizer is not { Active: true })
            {
                from = scene.Events!.GetValueOrDefault((from.SourceId, from.EventIndex), from);
                to = scene.Events!.GetValueOrDefault((to.SourceId, to.EventIndex), to);
            }
            if (UsesSpeedDistanceSnap)
                return to.TimeMs > from.TimeMs ? Math.Abs(to.X - from.X) / (to.TimeMs - from.TimeMs) : null;
            return DistanceSnap.Ratio(new(from.TimeMs, from.X), new(to.TimeMs, to.X),
                DistanceSnap.BaseVelocity(scene.Snapshot, from.TimeMs, scene.Timing));
        }
    }

    private void DrawDistanceLabels(ICanvas c, List<DistanceLabel> labels, TimelineTransform transform, Rect area,
        List<Rect>? occupied = null)
    {
        double endTime = transform.ViewStartMs + (transform.Bottom - area.Y) / transform.PixelsPerMs;
        int low = 0, high = labels.Count;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (labels[mid].Time < transform.ViewStartMs) low = mid + 1; else high = mid;
        }
        for (int i = low; i < labels.Count; i++)
        {
            var label = labels[i];
            if (label.Time > endTime) break;
            var bounds = new Rect((float)transform.Left + label.X,
                (float)transform.ToScreen(new(label.Time, 0)).Y - 9, label.Width, 18);
            if (bounds.X < area.X || bounds.Right > area.Right || bounds.Y < area.Y || bounds.Bottom > area.Bottom
                || occupied?.Any(r => Intersects(r, bounds)) == true) continue;
            c.Fill(bounds, Background, 3, .8f);
            c.Text(label.Text, bounds.X + 4, bounds.Y + 2, 11, Foreground, label.Width - 8);
            distanceLabelBounds.Add(bounds);
        }
    }
}
