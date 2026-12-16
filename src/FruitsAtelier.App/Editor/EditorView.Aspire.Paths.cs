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
        float w = Math.Abs(a.X - b.X), h = Math.Abs(a.Y - b.Y);
        return new(Math.Min(a.X, b.X) - Math.Max(0, 5 - w / 2), Math.Min(a.Y, b.Y) - Math.Max(0, 5 - h / 2),
            Math.Max(10, w), Math.Max(10, h));
    }

    private static List<SliderVertex> PathControls(CurveTrack path, bool brush)
    {
        if (brush) return path.Nodes.Select(n => new SliderVertex(n.Id, Point(n), SliderCurveType.Linear)).ToList();
        var vertices = SliderControlEditing.Vertices(path);
        // A straight segment exposes one midpoint. It becomes a real quadratic
        // control only if the user bends it.
        for (int i = vertices.Count - 2; i >= 0; i--)
            if (vertices[i].Type == SliderCurveType.Linear && vertices[i + 1].Type is not null)
                vertices.Insert(i + 1, new(Guid.Empty, MapPoint.Lerp(vertices[i].Point, vertices[i + 1].Point, .5), null));
        return vertices;
    }

    private bool TryBeginDtbPath(float x, float y)
    {
        var selected = SelectedDtb();
        if (!DodgeActive && selected is null || notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction) return false;
        EnsureDtbIndex();
        Guid focus = default;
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
                if (!brush && NearCurve(cut.Path, point))
                {
                    focus = grid.Group;
                    if (hit is null) focusedCut = cut.Path.Id;
                }
            }
            if (!active && focus == Guid.Empty && frame.Contains(x, y) && HitCatchObject(x, y) is null
                && Math.Min(Math.Min(x - frame.X, frame.Right - x), Math.Min(y - frame.Y, frame.Bottom - y)) < 5)
                focus = grid.Group;
        }
        if (hit is null && focus == Guid.Empty) return false;
        var id = hit?.Corridor?.Group ?? target?.Group ?? focus;
        SelectDtbGroup(id);
        if (dtbMembers.ContainsKey(id) && DtbOf(selection)?.Group != id) return true;
        if (dtbFrames.ContainsKey(id)) gridTarget = id;
        if (hit is null) return true;
        if (target is not null && hit.Cut is { } moving)
        {
            focusedCut = moving.Path.Id;
            PrepareCut(target, moving, hit.Index);
        }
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
            for (int i = 0; i < controls.Count; i++)
            {
                var v = controls[i];
                if (!active && v.Type is null) continue;
                var p = Screen(v.Point);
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

    private void MoveDtbPath(float x, float y)
    {
        mouseX = x; mouseY = y;
        if (pathDrag is not { } edit) return;
        pathPreview = null;
        if (Math.Abs(x - dragStartX) + Math.Abs(y - dragStartY) < 2) return;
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
        pathDrag = null;
        pathPreview = null;
        cutSource = [];
    }

    private void FinishDtbPath(float x, float y)
    {
        MoveDtbPath(x, y);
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
