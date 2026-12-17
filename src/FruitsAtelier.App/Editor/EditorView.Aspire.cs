using System.Numerics;
using System.Runtime.InteropServices;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly List<MapPoint> aspireStroke = [], aspireFruits = [];
    private readonly List<Vector2> corridorPath = [];
    private Vector2[] corridorScreen = [];
    private readonly List<double> wallOffsets = [];
    private readonly List<BeatGridLine> aspireGrid = [];

    private void ClearAspireGesture()
    {
        shapeDraft = null;
        shapeDrag = null;
        ClearErasePreview();
        aspireStroke.Clear();
        aspireFruits.Clear();
        corridorPath.Clear();
        corridorScreen = [];
        wallOffsets.Clear();
        fillOverflow = false;
        if (drag == DragKind.DtbPath) EndDtbPathDrag();
        if (drag == DragKind.Aspire) drag = DragKind.None;
    }

    private MapPoint AspirePoint(float x, float y)
    {
        if (DodgeActive && gridTool != GridTool.Brush) return MapAt(x, y, true);
        var point = Transform.ToMap(x, y);
        return new(Math.Clamp(point.TimeMs, 0, EditableDurationMs), Math.Clamp(point.X, 0, 512));
    }

    private void BeginAspirePlacement(float x, float y)
    {
        if (!FruitPlacementContains(x, y) || aspireImageTask is not null || LegacyDropletRefreshBusy) return;
        if (notesLocked) { StatusMessage = L.Get("assist.locked"); return; }
        ClearAspireGesture();
        drag = DragKind.Aspire;
        if (gridTool == GridTool.Rect) BeginRectNavigation(x, y);
        aspireStroke.Add(AspirePoint(x, y));
        if (DodgeActive && gridTool == GridTool.None)
        {
            BuildDodgeRow(aspireStroke[0]);
            CommitAspirePlacement();
        }
        else MoveAspirePlacement(x, y);
    }

    private void MoveAspirePlacement(float x, float y)
    {
        mouseX = x; mouseY = y;
        if (shapeDrag is not null) { MoveShape(x, y); return; }
        var point = AspirePoint(x, gridTool == GridTool.Rect ? Math.Clamp(y, plot.Y, plot.Bottom) : y);
        if (gridTool == GridTool.Brush && aspireStroke.Count == 1 && point == aspireStroke[0])
        {
            PreviewBrush();
            return;
        }
        if (aspireBrush == AspireBrush.Draw || gridTool == GridTool.Brush)
        {
            var last = Screen(aspireStroke[^1]);
            if (Math.Abs(last.X - x) + Math.Abs(last.Y - y) < 2) return;
            AppendAspirePoint(point);
        }
        else if (aspireStroke.Count == 1) aspireStroke.Add(point);
        else aspireStroke[1] = point;
        aspireFruits.Clear();
        if (gridTool == GridTool.Rect) BuildDtbGrid(aspireStroke[0], point);
        else if (gridTool == GridTool.Brush) PreviewBrush();
        else FillAspireShape();
    }

    private void AppendAspirePoint(MapPoint point)
    {
        if (aspireStroke.Count >= 2048)
        {
            for (int i = 1; i < 1024; i++) aspireStroke[i] = aspireStroke[i * 2];
            aspireStroke.RemoveRange(1024, 1024);
        }
        aspireStroke.Add(point);
    }

    private void BuildDodgeRow(MapPoint head, CurveTrack? corridor = null, DtbElement? settings = null)
    {
        bool walls = settings is not null ? settings.Kind == DtbKind.Corridor : tool == Tool.Slider;
        int gap = settings?.Gap ?? Gap;
        int pitch = settings?.Step ?? Pitch;
        var density = settings?.Distribution ?? distribution;
        var sides = walls ? settings?.Sides ?? corridorSides : DtbSides.Both;
        fillOverflow = false;
        aspireFruits.Clear();
        wallOffsets.Clear();
        corridorPath.Clear();
        double left = head.X, right = head.X;
        if (corridor is not null)
        {
            var start = Screen(head);
            corridorPath.Add(new(start.X, start.Y));
            for (int segment = 0; segment < corridor.Nodes.Count - 1; segment++)
            {
                int steps = CurveMath.SegmentKind(corridor, segment) == CurveKind.Linear ? 1 : 64;
                for (int i = 1; i <= steps; i++)
                {
                    var point = CurveMath.Evaluate(corridor, segment, (double)i / steps);
                    left = Math.Min(left, point.X);
                    right = Math.Max(right, point.X);
                    var screen = Screen(point);
                    corridorPath.Add(new(screen.X, screen.Y));
                }
            }
        }

        if (walls)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                double offset = sign * gap / 2d;
                if (left + offset >= 0 && right + offset <= 512) wallOffsets.Add(offset);
            }
            if (wallOffsets.Count == 0 || sides == DtbSides.None) return;
        }

        AddLine(head);
        if (corridor is not { Nodes.Count: >= 2 }) return;
        var tail = Point(corridor.Nodes[^1]);
        SnapTiming().FillGrid(head.TimeMs, tail.TimeMs, settings?.Divisor ?? divisor, aspireGrid);
        double previous = OsuBeatmapWriter.QuantizeTime(head.TimeMs);
        double last = OsuBeatmapWriter.QuantizeTime(tail.TimeMs);
        foreach (var line in aspireGrid)
        {
            double time = OsuBeatmapWriter.QuantizeTime(line.TimeMs);
            if (time <= previous || time >= last) continue;
            AddLine(new(line.TimeMs, CurveMath.PositionAtTime(corridor, line.TimeMs)));
            if (fillOverflow) return;
            previous = time;
        }
        if (last > previous) AddLine(tail);

        void AddLine(MapPoint centre)
        {
            if ((sides & DtbSides.Left) != 0) AddSide(centre, -1);
            if ((sides & DtbSides.Right) != 0) AddSide(centre, 1);
            if (aspireFruits.Count <= FillLimit) return;
            fillOverflow = true;
            aspireFruits.Clear();
        }

        void AddSide(MapPoint centre, int sign)
        {
            int first = walls ? 1 : 0;
            double inner = centre.X + sign * gap / 2d;
            double outer = sign < 0 ? 0 : 512;
            if (inner is < 0 or > 512) return;
            double span = Math.Abs(outer - inner);
            if (density == DtbDistribution.Even)
            {
                int steps = (int)(span / pitch);
                for (int i = first; i <= steps; i++)
                    aspireFruits.Add(new(centre.TimeMs, inner + sign * i * pitch));
                if (Math.Round(inner + sign * steps * pitch, MidpointRounding.AwayFromZero) != outer)
                    aspireFruits.Add(new(centre.TimeMs, outer));
                return;
            }
            int intervals = (int)Math.Round(span / pitch, MidpointRounding.AwayFromZero);
            double bias = density == DtbDistribution.Inner ? -.55 : .55;
            for (int i = first; i <= intervals; i++)
            {
                double u = intervals == 0 ? 0 : (double)i / intervals;
                aspireFruits.Add(new(centre.TimeMs, inner + sign * span * (u + bias * u * (1 - u))));
            }
        }
    }

    private void FinishAspirePlacement(float x, float y)
    {
        MoveAspirePlacement(x, y);
        if (shapeDrag is { } edit)
        {
            if (edit.Moved && shapeDraft is { } shape) CommitAspirePlacement(replacement: edit.Element, shape: shape);
            else
            {
                ClearAspireGesture();
                if (aspireBrush == AspireBrush.Draw && DrawLayerAt(x, y) is not null) ChangeTool(Tool.Select);
            }
            return;
        }
        if (gridTool == GridTool.Rect && aspireStroke[0] == aspireStroke[^1]
            && Math.Abs(x - dragStartX) + Math.Abs(y - dragStartY) < 3)
        {
            EnsureDtbIndex();
            if (dtbFrames.Values.LastOrDefault(g => g.Fill is null && GridFrame(g).Contains(x, y)) is { } frame)
            {
                ClearAspireGesture();
                dtbInspectorCollapsed = false;
                SelectDtbGroup(frame.Group);
                return;
            }
        }
        if (aspireBrush == AspireBrush.Image && aspireStroke.Count == 2)
        {
            var start = Screen(aspireStroke[0]);
            if (Math.Abs(start.X - x) + Math.Abs(start.Y - y) < 2)
            {
                ClearAspireGesture();
                var placed = Document.DtbGrids.LastOrDefault(g => g.Fill?.Mask is not null && GridFrame(g).Contains(x, y));
                if (placed is not null)
                {
                    ChangeTool(Tool.Select);
                    SelectDtbGroup(placed.Group);
                }
                return;
            }
        }
        if (aspireBrush == AspireBrush.Draw && aspireStroke.Count == 1)
        {
            ClearAspireGesture();
            PickDrawLayer(x, y);
            return;
        }
        if (gridTool == GridTool.Brush) { CommitCut(); return; }
        CommitAspirePlacement(shape: shapeDraft);
    }

    private void CommitAspirePlacement(CurveTrack? corridor = null, DtbElement? replacement = null, MapPoint? row = null,
        DtbGrid? shape = null, bool combineDraw = false)
    {
        try
        {
            if (gridTool == GridTool.Curve && corridor is not null && replacement is null)
            {
                PreviewCutCurve(corridor, Gap);
                CommitCut(corridor);
                return;
            }
            if (corridor is not null) BuildDodgeRow(Point(corridor.Nodes[0]), corridor, replacement);
            else if (row.HasValue) BuildDodgeRow(row.Value, settings: replacement);
            if (fillOverflow) { StatusMessage = L.Get("aspire.limit"); return; }
            if (corridor is null ? aspireFruits.Count == 0 : wallOffsets.Count == 0)
            { StatusMessage = L.Get("aspire.empty"); return; }
            drag = DragKind.None;
            var kind = corridor is not null ? DtbKind.Corridor : gridTool == GridTool.Rect ? DtbKind.Grid : DtbKind.Row;
            var element = replacement ?? (shape is not null
                ? new DtbElement(shape.Group, DtbKind.Shape, Gap, fillStep, DtbDistribution.Even, DtbSides.None, divisor)
                : DodgeActive
                ? new DtbElement(Guid.NewGuid(), kind, Gap, Pitch, distribution, corridorSides, divisor) : null);
            bool Replaced(Fruit fruit) => fruit.Dtb is { } parent &&
                (parent.Group == replacement?.Group || combineDraw && IsDrawGroup(parent.Group));
            var previous = replacement is null ? [] : Document.Fruits.Where(Replaced).ToArray();
            if (shape is not null && replacement is not null)
            {
                previous = [.. previous, .. shape.Hidden];
                shape.Hidden.Clear();
            }
            var previousWalls = replacement is null ? [] : Document.Tracks.Where(t => t.Dtb?.Group == replacement.Group).ToArray();
            var occupied = Document.Fruits.Where(f => replacement is null || !Replaced(f))
                .Select(f => GridCell(new(f.TimeMs, f.X))).ToHashSet();
            var retained = shape is not null && previous.Length > 0
                ? previous.ToLookup(f => GridCell(new(f.TimeMs, f.X))) : null;
            var fruits = aspireFruits.Where(p => occupied.Add(GridCell(p))).Select((p, i) =>
                {
                    var fruit = retained is not null ? retained[GridCell(p)].FirstOrDefault() ?? new Fruit()
                        : i < previous.Length ? previous[i] : new Fruit();
                    // A translated lattice can round differently when sampled again. Appending a stroke keeps existing cells exact.
                    var point = shapeDrag is { Vertex: < 0, Corner: 0 } && fruit.Dtb is not null
                        ? new MapPoint(fruit.TimeMs, fruit.X) : p;
                    return (fruit, point);
                }).ToArray();
            if (fruits.Length == 0 && corridor is null) { StatusMessage = L.Get("aspire.empty"); return; }
            bool previousCombo = nextFruitNewCombo;
            string label = L.Get(shape is null ? "aspire.dtb" : shape.Fill!.Mask is null ? "aspire.draw" : "aspire.image");
            if (!Edit(label, () =>
            {
                if (replacement is not null)
                {
                    Document.Fruits.RemoveAll(Replaced);
                    if (combineDraw) Document.DtbGrids.RemoveAll(g => g.Group != replacement.Group && g.Fill is { Mask: null });
                    Document.Tracks.RemoveAll(t => t.Dtb?.Group == replacement.Group);
                }
                if (fruits.Length > 0)
                {
                    // ObjectFlags resolves IDs by scanning its document. Keep each
                    // lookup local even for a dense fill on an imported difficulty.
                    var local = replacement is null && (nextNormalBank != 0 || nextAdditionBank != 0 || nextSounds != 0 || nextFruitNewCombo)
                        ? new MapDocument() : null;
                    foreach (var (fruit, point) in fruits)
                    {
                        fruit.TimeMs = point.TimeMs;
                        fruit.X = point.X;
                        fruit.Dtb = element is { Kind: DtbKind.Row }
                            ? element with { OffsetX = point.X - (row ?? aspireStroke[0]).X } : element;
                        if (local is not null)
                        {
                            local.Fruits.Add(fruit);
                            ApplyPlacementFlags(fruit.Id, local);
                            local.Fruits.Clear();
                        }
                        Document.Fruits.Add(fruit);
                    }
                    Document.DurationMs = Math.Max(Document.DurationMs, fruits[^1].point.TimeMs);
                }
                if (shape is not null)
                {
                    int index = Document.DtbGrids.FindIndex(g => g.Group == shape.Group);
                    if (index >= 0) Document.DtbGrids[index] = shape;
                    else Document.DtbGrids.Add(shape);
                }
                if (element is { Kind: DtbKind.Grid })
                    Document.DtbGrids.Add(new() { Group = element.Group, Start = aspireStroke[0], End = aspireStroke[^1] });
                if (corridor is not null) AddDodgeWalls(corridor, element!, previousWalls);
            }))
            { nextFruitNewCombo = previousCombo; return; }
            if (shape?.Fill?.Mask is not null && replacement is null)
            {
                ChangeTool(Tool.Select);
                dtbInspectorCollapsed = false;
            }
            if (shape is not null)
            {
                int brush = shapeOperation.Sign;
                SelectDtbGroup(shape.Group);
                if (shape.Fill!.Mask is null && (brush != 0 || aspireBrush == AspireBrush.Draw))
                    shapeOperation = (shape.Group, brush == 0 ? 1 : brush);
            }
            else if (replacement is not null) SelectDtbGroup(replacement.Group);
            else Select(Guid.Empty);
            if (element is { Kind: DtbKind.Grid }) gridTarget = element.Group;
            StatusMessage = shape is not null && replacement is null
                ? L.Get(shape.Fill!.Mask is null ? "aspire.shapePlaced" : "aspire.imagePlaced", fruits.Length)
                : shapeOperation != default ? L.Get("aspire.regionHint") : L.Get("aspire.placed", fruits.Length, wallOffsets.Count);
        }
        finally { ClearAspireGesture(); }
    }

    private void AddDodgeWalls(CurveTrack corridor, DtbElement element, CurveTrack[] previous)
    {
        Document.DurationMs = Math.Max(Document.DurationMs, CurveMath.EndTimeMs(corridor));
        var walls = new List<CurveTrack>();
        foreach (double offset in wallOffsets)
        {
            var old = previous.FirstOrDefault(t => Math.Sign(t.Dtb!.OffsetX) == Math.Sign(offset));
            var track = old?.DeepClone() ?? corridor.DeepClone();
            if (old is null)
            {
                track.Id = Guid.NewGuid();
                track.DropletMode = SliderDropletMode.Derandomize;
                track.Name = L.Get("editor.track.defaultName", Document.Tracks.Count + 1);
            }
            else
            {
                track.Kind = corridor.Kind;
                track.Nodes.Clear();
                track.Nodes.AddRange(corridor.DeepClone().Nodes);
            }
            // The walls share geometry but each owns its parent, anchor and control IDs.
            for (int i = 0; i < track.Nodes.Count; i++)
            {
                var node = track.Nodes[i];
                var original = old?.Nodes.ElementAtOrDefault(i);
                node.X += offset;
                node.Id = original?.Id ?? Guid.NewGuid();
                if (node.OutgoingCurve is { } curve)
                    for (int j = 0; j < curve.Controls.Count; j++)
                        curve.Controls[j].Id = original?.OutgoingCurve?.Controls.ElementAtOrDefault(j)?.Id ?? Guid.NewGuid();
            }
            track.Dtb = element with { OffsetX = offset };
            track.SliderVelocityMultiplier = null;
            Document.Tracks.Add(track);
            if (previous.Length == 0) ApplyPlacementFlags(track.Id);
            walls.Add(track);
        }

        // Different tiny-droplet offsets can require different speeds, but a shared
        // exported head can carry only one inherited velocity.
        var result = editorWriteCache.Convert(Document, compensateTinyDroplets);
        if (!result.Success) throw new InvalidDataException(result.Diagnostics.First());
        double time = OsuBeatmapWriter.QuantizeTime(corridor.Nodes[0].TimeMs);
        var simultaneous = result.Sliders.Where(s => OsuBeatmapWriter.QuantizeTime(s.StartTimeMs) == time).ToArray();
        double sv = simultaneous.Max(s => s.SliderVelocityMultiplier);
        if (simultaneous.Length > 1)
            foreach (var wall in walls)
                wall.SliderVelocityMultiplier = sv * Document.EffectiveSliderMultiplier / Document.SliderMultiplier;
        var output = OsuBeatmapWriter.Serialize(Document, compensateTinyDroplets, editorWriteCache);
        if (!output.ObjectSequenceMatches) throw new InvalidDataException(output.Diagnostics.FirstOrDefault() ?? L.Get("core.conversion.incomplete"));
        editorWriteCache.RememberMultiplier(Document, output, compensateTinyDroplets);
    }

    private void DrawAspirePlacement(ICanvas c)
    {
        float radius = CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512;
        if (GridActive && gridTool == GridTool.Brush)
        {
            DrawGridCut(c, null, radius);
            return;
        }
        if (DodgeActive && gridTool != GridTool.Rect)
        {
            MapPoint centre;
            if (draftTrack != Guid.Empty && SelectedTrack is { } draft)
            {
                centre = Point(draft.Nodes[0]);
                if (!LegacyMode && !DrawingStroke && PlacementGhostPoint(corridor: true) is { } next)
                {
                    draft = draft.DeepClone();
                    if (AppendDraftAnchor(draft, next, StraightPointPlacement) is not null)
                        AssistPen(draft, StraightPointPlacement);
                }
                if (gridTool == GridTool.Curve) { DrawGridCut(c, draft, radius); return; }
                BuildDodgeRow(centre, draft);
            }
            else
            {
                if (!FruitPlacementContains(mouseX, mouseY) || drag != DragKind.None || notesLocked
                    || menu >= 0 || contextItems.Count > 0 || editField >= 0 || PointerOverCanvasBackgroundDim) return;
                if (gridTool == GridTool.Curve) { DrawGridCut(c, null, radius); return; }
                centre = tool == Tool.Slider && PlacementGhostPoint(corridor: true) is { } start
                    ? start : AspirePoint(mouseX, mouseY);
                BuildDodgeRow(centre);
            }
            var p = Screen(centre);
            float half = Gap / 2f * PlayfieldScale;
            c.Line(Math.Max(Playfield.X, p.X - half), p.Y, Math.Min(Playfield.Right, p.X + half), p.Y, Gold, 2);
            c.Line(p.X, p.Y - 5, p.X, p.Y + 5, Gold, 2);
            // Native canvases cache geometry by path identity. Share one immutable path between the walls.
            if (!CollectionsMarshal.AsSpan(corridorPath).SequenceEqual(corridorScreen))
                corridorScreen = corridorPath.ToArray();
            if (corridorScreen.Length > 1 && (!showTargets || !LegacyMode && !DrawingStroke))
                c.Polyline(corridorScreen, 0, 0, 1, Gold, 1.5f, .8f);
            foreach (double offset in wallOffsets)
            {
                float dx = (float)offset * PlayfieldScale;
                if (corridorScreen.Length > 1)
                {
                    c.Polyline(corridorScreen, dx, 0, 1, Accent, Math.Max(2, radius * .8f), .55f);
                    var end = corridorScreen[^1];
                    c.Circle(end.X + dx, end.Y, radius, Accent, opacity: .65f);
                }
                c.Circle(p.X + dx, p.Y, radius, Accent, opacity: .65f);
            }
        }
        else if (drag != DragKind.Aspire) return;
        else if (aspireStroke.Count > 1)
        {
            var last = Screen(aspireStroke[^1]);
            if (aspireImage is not null && shapeDraft is not null) c.Stroke(GridFrame(shapeDraft), Gold);
            else if (gridTool == GridTool.Rect)
            {
                var a = Screen(aspireStroke[0]);
                c.Stroke(new(Math.Min(a.X, last.X), Math.Min(a.Y, last.Y), Math.Abs(a.X - last.X), Math.Abs(a.Y - last.Y)), Gold);
            }
            else foreach (var p in aspireStroke)
            {
                var current = Screen(p);
                c.Line(last.X, last.Y, current.X, current.Y, Gold, 1.5f);
                last = current;
            }
        }
        foreach (var fruit in aspireFruits)
        {
            var p = Screen(fruit);
            if (p.Y < plot.Y - radius || p.Y > plot.Bottom + radius) continue;
            c.Circle(p.X, p.Y, radius, Accent, opacity: DodgeActive ? .55f : .22f);
            c.Circle(p.X, p.Y, Math.Clamp(radius * .22f, 1.5f, 4), Foreground);
        }
    }
}
