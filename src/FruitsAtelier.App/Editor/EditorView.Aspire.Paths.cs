using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record DtbDrag(CurveTrack Original, DtbElement? Corridor, DtbCut? Cut,
        List<SliderVertex> Controls, int Index, double OffsetX);
    private DtbDrag? pathDrag;
    private CurveTrack? pathPreview;
    private Guid focusedCut;

    private static CurveTrack CorridorCentre(CurveTrack wall)
    {
        var centre = wall.DeepClone();
        foreach (var node in centre.Nodes) node.X -= wall.Dtb!.OffsetX;
        centre.Dtb = null;
        centre.SliderVelocityMultiplier = null;
        return centre;
    }

    private Rect GridFrame(DtbGrid grid)
    {
        var a = Screen(grid.Start); var b = Screen(grid.End);
        if (gridResize is { } resize && resize.Grid == grid)
        {
            a = Screen(resize.Fixed);
            b = Screen(resize.Moving);
        }
        float w = Math.Abs(a.X - b.X), h = Math.Abs(a.Y - b.Y);
        return new(Math.Min(a.X, b.X) - Math.Max(0, 5 - w / 2), Math.Min(a.Y, b.Y) - Math.Max(0, 5 - h / 2),
            Math.Max(10, w), Math.Max(10, h));
    }

    private static List<SliderVertex> PathControls(CurveTrack path, bool brush)
    {
        if (brush) return path.Nodes.Select(n => new SliderVertex(n.Id, Point(n), SliderCurveType.Linear)).ToList();
        var vertices = SliderControlEditing.Vertices(path);
        // Midpoints on straight segments remain virtual until edited.
        for (int i = vertices.Count - 2; i >= 0; i--)
            if (vertices[i].Type == SliderCurveType.Linear && vertices[i + 1].Type is not null)
                vertices.Insert(i + 1, new(Guid.Empty, MapPoint.Lerp(vertices[i].Point, vertices[i + 1].Point, .5), null));
        return vertices;
    }

    private enum CorridorPointAction { InsertOrStraighten, ToggleBoundary, RestoreOrRemove }

    private bool TryEditCorridorPoint(float x, float y, CorridorPointAction action)
    {
        if (tool != Tool.Select || AspirePlacement || IsOsuCanvas || notesLocked || LegacyDropletRefreshBusy
            || history.HasActiveTransaction || drag != DragKind.None || SelectedDtb() is not { Kind: DtbKind.Corridor } element
            || !dtbWalls.TryGetValue(element.Group, out var wall) || wall.Nodes.Count < 2) return false;

        var path = CorridorCentre(wall);
        var controls = PathControls(path, false);
        var hit = controls.Where(v => Near(v.Point, x, y, 7)).OrderBy(v => PointerDistance(v.Point, x, y))
            .ThenBy(v => v.Type is null).FirstOrDefault();
        try
        {
            if (hit is null)
            {
                if (action != CorridorPointAction.InsertOrStraighten) return false;
                var point = MapAt(x, y, anchorSnap, clampX: false);
                if (point.TimeMs <= path.Nodes[0].TimeMs || point.TimeMs >= path.Nodes[^1].TimeMs) return false;
                var source = HitCatchObject(x, y)?.SourceId ?? HitSliderLocation(x, y)?.Id ?? HitBananaRectangle(x, y)?.Id;
                if (source.HasValue && !objectSelection.Contains(source.Value)) return false;
                int segment = path.Nodes.FindIndex(n => n.TimeMs > point.TimeMs) - 1;
                SliderControlEditing.Insert(path, segment, point, ControlCurveMath.ReferenceScale(Document.ApproachRate), allowArcFallback: true);
            }
            else if (hit == controls[0] || hit == controls[^1]) return true;
            else if (hit.Id == Guid.Empty)
            {
                if (action == CorridorPointAction.RestoreOrRemove) return true;
                controls[controls.IndexOf(hit)] = hit with { Id = Guid.NewGuid(), Type = SliderCurveType.Linear };
                controls.RemoveAll(v => v.Id == Guid.Empty);
                SliderControlEditing.Apply(path, controls);
            }
            else if (action == CorridorPointAction.RestoreOrRemove && hit.Type is null)
                SliderControlEditing.Remove(path, [hit.Id]);
            else if (action != CorridorPointAction.InsertOrStraighten || hit.Type is null)
                SliderControlEditing.ToggleBoundary(path, hit.Id);
            else return true;
        }
        catch (ArgumentException error) { StatusMessage = error.Message; return true; }
        CommitAspirePlacement(path, element);
        return true;
    }

    private bool TryBeginDtbPath(float x, float y)
    {
        var selected = SelectedDtb();
        if (!DodgeActive && selected is null || notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction) return false;
        EnsureDtbIndex();
        Guid focus = default, focusPath = default;
        float lineDistance = 6;
        float best = 7;
        DtbGrid? target = null;
        DtbDrag? hit = null;
        var point = Transform.ToMap(x, y);
        foreach (var (group, wall) in dtbWalls)
        {
            bool active = selected?.Group == group;
            if (!active && !DodgeActive || wall.Nodes.Count < 2) continue;
            if (!active && (point.TimeMs < wall.Nodes[0].TimeMs - 10 / pixelsPerMs || point.TimeMs > wall.Nodes[^1].TimeMs + 10 / pixelsPerMs)) continue;
            var centre = CorridorCentre(wall);
            var controls = PathControls(centre, false);
            Test(centre, controls, wall.Dtb, null, null, 0, active);
            if (active)
                foreach (var side in Document.Tracks)
                    if (side.Dtb?.Group == group) Test(centre, controls, wall.Dtb, null, null, side.Dtb.OffsetX, false);
            if (focus == Guid.Empty && NearCurve(centre, point)) focus = group;
        }
        foreach (var grid in dtbFrames.Values)
        {
            if (grid.Fill is not null) continue;
            bool active = selected?.Group == grid.Group;
            if (!DodgeActive && !active) continue;
            var frame = GridFrame(grid);
            if (!active && (frame.Bottom < plot.Y || frame.Y > plot.Bottom)) continue;
            var selectedCut = active ? FocusedPath(grid) : null;
            foreach (var cut in grid.Cuts)
            {
                bool brush = cut.BrushScale > 0;
                var controls = PathControls(cut.Path, brush);
                Test(cut.Path, controls, null, grid, cut, 0, selectedCut == cut);
                float distance = CutDistance(cut, x, y);
                if (distance < lineDistance || distance == lineDistance && selectedCut == cut)
                {
                    lineDistance = distance;
                    focus = grid.Group;
                    focusPath = cut.Path.Id;
                }
            }
            if (!active && focus == Guid.Empty && frame.Contains(x, y) && HitCatchObject(x, y) is null
                && Math.Min(Math.Min(x - frame.X, frame.Right - x), Math.Min(y - frame.Y, frame.Bottom - y)) < 5)
                focus = grid.Group;
        }
        if (GridCornerAt(x, y) is { } corner && (hit is null ||
            selected?.Group == corner.Grid.Group && FocusedPath(corner.Grid) is null))
        {
            BeginGridResize(corner.Grid, corner.Corner, x, y);
            return true;
        }
        if (hit is null && focus == Guid.Empty) return false;
        var id = hit?.Corridor?.Group ?? target?.Group ?? focus;
        if (dtbMembers.TryGetValue(id, out var parents) && !CanSelectCollaborationObject(parents[0])) return true;
        var pathId = hit is null ? focusPath : hit.Cut?.Path.Id ?? Guid.Empty;
        if (hit is null && pathId != Guid.Empty && FocusedPath(dtbFrames[id]) is { } body && body.Path.Id == pathId)
        {
            target = dtbFrames[id];
            hit = new(body.Path, null, body, [], -1, 0);
        }
        if (pathId != Guid.Empty) SelectCut(dtbFrames[id], pathId);
        else SelectDtbGroup(id);
        if (dtbFrames.ContainsKey(id)) gridTarget = id;
        if (hit is null) return true;
        if (target is not null && hit.Cut is { } moving) PrepareCut(target, moving, hit.Index);
        pathDrag = hit;
        dragStartX = x; dragStartY = y;
        drag = DragKind.DtbPath;
        return true;

        bool NearCurve(CurveTrack path, MapPoint point) =>
            point.TimeMs >= path.Nodes[0].TimeMs && point.TimeMs <= path.Nodes[^1].TimeMs
            && Math.Abs(CurveMath.PositionAtTime(path, point.TimeMs) - point.X) * PlayfieldScale < 5;

        void Test(CurveTrack path, List<SliderVertex> controls, DtbElement? corridor, DtbGrid? grid,
            DtbCut? cut, double offset, bool active)
        {
            (float X, float Y) last = (float.MinValue, float.MinValue);
            for (int i = 0; i < controls.Count; i++)
            {
                var v = controls[i];
                if (!active && v.Type is null) continue;
                var p = Screen(v.Point);
                if (cut is { BrushScale: > 0 } && !ShowBrushPoint(ref last, p, i == controls.Count - 1)) continue;
                float dx = p.X + (float)offset * PlayfieldScale - x, dy = p.Y - y;
                float distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance > 7) continue;
                distance -= (active ? 1 : 0) + (v.Type is not null ? .5f : 0);
                if (distance >= best) continue;
                best = distance;
                hit = new(path, corridor, cut, controls, i, offset);
                target = grid;
            }
        }
    }

    private float CutDistance(DtbCut cut, float x, float y)
    {
        float best = float.MaxValue;
        var path = cut.Path;
        var a = Screen(Point(path.Nodes[0]));
        for (int i = 0; i + 1 < path.Nodes.Count; i++)
        {
            var end = Screen(Point(path.Nodes[i + 1]));
            if (y + 6 < Math.Min(a.Y, end.Y) || y - 6 > Math.Max(a.Y, end.Y)) { a = end; continue; }
            int steps = cut.BrushScale > 0 || CurveMath.SegmentKind(path, i) == CurveKind.Linear ? 1 : 40;
            for (int j = 1; j <= steps; j++)
            {
                var b = j == steps ? end : Screen(CurveMath.Evaluate(path, i, (double)j / steps));
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float u = Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / Math.Max(.001f, dx * dx + dy * dy), 0, 1);
                float ex = x - a.X - u * dx, ey = y - a.Y - u * dy;
                best = Math.Min(best, ex * ex + ey * ey);
                a = b;
            }
        }
        return MathF.Sqrt(best);
    }

    private void MoveDtbPath(float x, float y)
    {
        mouseX = x; mouseY = y;
        if (gridResize is { } resize) { MoveGridResize(resize, x, y); return; }
        if (pathDrag is not { } edit) return;
        if (Math.Abs(x - dragStartX) + Math.Abs(y - dragStartY) < 2) { pathPreview = null; return; }
        if (edit.Index < 0 && edit.Cut is { } body)
        {
            var delta = Transform.ToMap(x, y) - Transform.ToMap(dragStartX, dragStartY);
            if (body.BrushScale == 0)
            {
                var start = Point(edit.Original.Nodes[0]);
                var next = start + delta;
                double time = snap ? SnapTiming().Snap(next.TimeMs, divisor) : next.TimeMs;
                delta = new(Math.Abs(y - dragStartY) < 1 ? 0 : time - start.TimeMs,
                    Math.Abs(x - dragStartX) < 1 ? 0 : SnapX(next.X) - start.X);
            }
            pathPreview ??= edit.Original.DeepClone();
            if (!TranslateCut(edit.Original, pathPreview, delta)) { pathPreview = null; return; }
            cutIds.Clear();
            AddCut(body with { Path = pathPreview }, cutIds);
            return;
        }
        pathPreview = null;
        var v = edit.Controls[edit.Index];
        bool endpoint = edit.Index == 0 || edit.Index == edit.Controls.Count - 1;
        var p = v.Type is not null && edit.Cut is not { BrushScale: > 0 }
            ? MapAt(x, y, endpoint || anchorSnap, clampX: false) : Transform.ToMap(x, y);
        p = new(Math.Abs(y - dragStartY) < 1 ? v.Point.TimeMs : p.TimeMs,
            Math.Abs(x - dragStartX) < 1 ? v.Point.X : p.X - edit.OffsetX);
        if (v.Type is not null) p = new(Math.Clamp(p.TimeMs, 0, EditableDurationMs), Math.Clamp(p.X, 0, 512));
        if (p == v.Point) return;
        var path = edit.Original.DeepClone();
        if (edit.Cut is { BrushScale: > 0 })
        {
            path.Nodes[edit.Index].TimeMs = p.TimeMs;
            path.Nodes[edit.Index].X = p.X;
        }
        else if (v.Type is not null && !path.Nodes.Any(n => n.OutgoingCurve is not null))
        {
            if (!CurveMath.TryMoveAnchor(path, v.Id, p.TimeMs, p.X, out var error)) { StatusMessage = error; return; }
        }
        else
        {
            var vertices = new List<SliderVertex>(edit.Controls);
            vertices[edit.Index] = v with { Point = p, Id = v.Id == Guid.Empty ? Guid.NewGuid() : v.Id };
            vertices.RemoveAll(vertex => vertex.Id == Guid.Empty);
            try { SliderControlEditing.Apply(path, vertices, allowArcFallback: true); }
            catch (ArgumentException error) { StatusMessage = error.Message; return; }
        }
        pathPreview = path;
        if (edit.Corridor is { } corridor) BuildDodgeRow(Point(path.Nodes[0]), path, corridor);
        else if (edit.Cut is { } moving)
        {
            cutIds.Clear();
            if (moving.BrushScale == 0) AddCurve(path, moving.Gap, cutIds);
            else
            {
                var nodes = path.Nodes;
                for (int i = edit.Index; i <= Math.Min(edit.Index + 1, nodes.Count - 1); i++)
                    AddBrushSegment(Point(nodes[Math.Max(0, i - 1)]), Point(nodes[i]), moving.BrushScale, moving.Gap, cutIds);
            }
        }
    }

    private void EndDtbPathDrag()
    {
        drag = DragKind.None;
        gridResize = null;
        pathDrag = null;
        pathPreview = null;
        cutSource = [];
    }

    private void FinishDtbPath(float x, float y)
    {
        MoveDtbPath(x, y);
        if (gridResize is { } resize)
        {
            try { CommitGridResize(resize); }
            finally { ClearAspireGesture(); }
            return;
        }
        var edit = pathDrag;
        var path = pathPreview;
        if (edit is null || path is null) { ClearAspireGesture(); return; }
        drag = DragKind.None;
        try
        {
            if (edit.Corridor is { } corridor) CommitAspirePlacement(path, corridor);
            else CommitCut(path, edit.Cut);
        }
        finally { EndDtbPathDrag(); }
    }
}
