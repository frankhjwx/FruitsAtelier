using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool ReplacingCorridor(Guid id) => pathPreview is not null && pathDrag?.Corridor is { } moving
        && DtbOf(id)?.Group == moving.Group;

    private DtbCut? FocusedPath(DtbGrid grid) =>
        focusedCut == Guid.Empty || grid.Group != gridTarget ? null : grid.Cuts.Find(cut => cut.Path.Id == focusedCut);

    private void DrawDtbPaths(ICanvas c)
    {
        var selected = SelectedDtb();
        if (!DodgeActive && selected is null || IsOsuCanvas) return;
        EnsureDtbIndex();
        float radius = CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512;
        bool select = tool == Tool.Select && !AspirePlacement;
        var hover = drag == DragKind.None ? GridCornerAt(mouseX, mouseY) : null;
        foreach (var grid in dtbFrames.Values)
        {
            if (grid.Fill is not null) continue;
            bool active = (select || gridTool == GridTool.Rect) && selected?.Group == grid.Group;
            if (!DodgeActive && !active) continue;
            var frame = GridFrame(grid);
            bool target = active || GridActive && gridTool != GridTool.Rect && gridTarget == grid.Group;
            if (frame.Bottom < plot.Y || frame.Y > plot.Bottom)
            {
                if (!target) continue;
            }
            else
            {
                uint colour = target ? Accent : Muted;
                c.StrokeOpacity(frame, Background, target ? 4 : 3, 0, .8f);
                c.StrokeOpacity(frame, colour, target ? 1.6f : 1, 0, target ? .95f : .7f);
                float tick = Math.Min(12, Math.Min(frame.Width, frame.Height) / 3);
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? frame.X : frame.Right, y = i < 2 ? frame.Y : frame.Bottom;
                    c.Line(x, y, x + (i % 2 == 0 ? tick : -tick), y, colour, 3);
                    c.Line(x, y, x, y + (i < 2 ? tick : -tick), colour, 3);
                    bool hot = hover == (grid, i + 1) || gridResize is { } r && r.Grid == grid && r.Corner == i + 1;
                    if (active || hot)
                    {
                        var handle = new Rect(x - 4, y - 4, 8, 8);
                        c.Fill(handle, hot ? Gold : Background, 1);
                        c.Stroke(handle, hot ? Foreground : colour, 1.5f, 1);
                    }
                }
            }
            if (gridResize is { } resize && resize.Grid == grid)
                foreach (var fruit in resize.Added)
                {
                    if (cutIds.Contains(fruit.Id)) continue;
                    var p = Screen(new(fruit.TimeMs, fruit.X));
                    if (p.Y < plot.Y - radius || p.Y > plot.Bottom + radius) continue;
                    c.Circle(p.X, p.Y, radius, Accent, opacity: .55f);
                    c.Circle(p.X, p.Y, 3, Foreground);
                }
            if (!select && !target) continue;
            var focus = active ? FocusedPath(grid) : null;
            foreach (var cut in grid.Cuts)
            {
                if (cut == focus) continue;
                DrawCutLine(c, cut.Path, cut.BrushScale > 0, frame, false);
                if (select) DrawPathControls(c, cut.Path, cut.BrushScale > 0, false);
            }
            if (focus is null) continue;
            bool movingCut = pathDrag?.Cut == focus && pathPreview is not null;
            var path = movingCut ? pathPreview! : focus.Path;
            if (movingCut) DrawCutChanges(c, radius);
            DrawCutLine(c, path, focus.BrushScale > 0, frame, true);
            DrawPathControls(c, path, focus.BrushScale > 0, true);
        }
        if (!select) return;
        foreach (var (group, wall) in dtbWalls)
        {
            bool active = selected?.Group == group;
            if (!active && !DodgeActive || wall.Nodes.Count < 2) continue;
            if (!active && (wall.Nodes[^1].TimeMs < PresentationViewStart || wall.Nodes[0].TimeMs > PresentationViewStart + plot.Height / pixelsPerMs)) continue;
            bool moving = pathPreview is not null && pathDrag?.Corridor?.Group == group;
            var centre = moving ? pathPreview! : wall;
            double offset = moving ? 0 : -wall.Dtb!.OffsetX;
            if (moving)
            {
                foreach (double shift in wallOffsets)
                    DrawPathLine(c, centre, false, Accent, 3, 1, shift);
                foreach (var fruit in aspireFruits)
                {
                    var p = Screen(fruit);
                    if (p.Y < plot.Y - radius || p.Y > plot.Bottom + radius) continue;
                    c.Circle(p.X, p.Y, radius, Accent, opacity: .55f);
                    c.Circle(p.X, p.Y, 3, Foreground);
                }
            }
            DrawPathLine(c, centre, false, Gold, active ? 2 : 1, active ? .9f : .4f, offset);
            DrawPathControls(c, centre, false, active, offset, corridor: true);
        }
    }

    private void DrawCutLine(ICanvas c, CurveTrack path, bool brush, Rect frame, bool active)
    {
        DrawPathLine(c, path, brush, Muted, 1.5f, active ? .65f : .3f);
        c.Clip(frame);
        DrawPathLine(c, path, brush, active ? Gold : Accent, active ? 2.5f : 1.5f, active ? 1 : .8f);
        c.Unclip();
    }

    private void DrawPathLine(ICanvas c, CurveTrack path, bool brush, uint colour, float width, float opacity, double offset = 0)
    {
        float dx = (float)offset * PlayfieldScale;
        var previous = Screen(Point(path.Nodes[0]));
        for (int i = 0; i + 1 < path.Nodes.Count; i++)
        {
            var end = Screen(Point(path.Nodes[i + 1]));
            if (Math.Min(previous.Y, end.Y) > plot.Bottom || Math.Max(previous.Y, end.Y) < plot.Y) { previous = end; continue; }
            int steps = brush || CurveMath.SegmentKind(path, i) == CurveKind.Linear ? 1 : 40;
            for (int j = 1; j <= steps; j++)
            {
                var p = j == steps ? end : Screen(CurveMath.Evaluate(path, i, (double)j / steps));
                c.Line(previous.X + dx, previous.Y, p.X + dx, p.Y, colour, width, opacity);
                previous = p;
            }
        }
    }

    private static bool ShowBrushPoint(ref (float X, float Y) last, (float X, float Y) point, bool end)
    {
        if (!end && Math.Abs(point.X - last.X) + Math.Abs(point.Y - last.Y) < 22) return false;
        last = point;
        return true;
    }

    private void DrawPathControls(ICanvas c, CurveTrack path, bool brush, bool active, double offset = 0, bool corridor = false)
    {
        float dx = (float)offset * PlayfieldScale;
        if (active && !brush)
        {
            var controls = PathControls(path, false);
            var last = Screen(controls[0].Point);
            foreach (var v in controls)
            {
                var p = Screen(v.Point);
                if (v.Id != Guid.Empty) c.Line(last.X + dx, last.Y, p.X + dx, p.Y, Muted, 1, .7f);
                if (v.Type is null)
                {
                    c.Circle(p.X + dx, p.Y, 4.5f, Background);
                    c.Circle(p.X + dx, p.Y, 4.5f, v.Id == Guid.Empty ? Muted : Accent, false, 1.5f);
                }
                last = p;
            }
        }
        (float X, float Y) previous = (float.MinValue, float.MinValue);
        foreach (var node in path.Nodes)
        {
            var p = Screen(Point(node));
            if (brush && !ShowBrushPoint(ref previous, p, node == path.Nodes[^1])) continue;
            if (p.Y < plot.Y - 8 || p.Y > plot.Bottom + 8) continue;
            c.Circle(p.X + dx, p.Y, active ? 6 : 4, Background);
            if (corridor && active && node != path.Nodes[0] && node != path.Nodes[^1])
                c.Circle(p.X + dx, p.Y, 5, Error);
            else Diamond(c, p.X + dx, p.Y, active ? 5.5f : 3.5f, active ? Gold : Accent);
        }
    }
}
