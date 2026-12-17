using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool DrawLayerInput => AspireEnabled && !IsOsuCanvas && tool == Tool.Select && !GridActive
        && aspireBrush != AspireBrush.Image && !history.HasActiveTransaction && !LegacyDropletRefreshBusy;

    private (DtbGrid Shape, int Index)? DrawLayerAt(float x, float y)
    {
        if (!DrawLayerInput || !plot.Contains(x, y) || Document.DtbGrids.Count == 0) return null;
        long highest = -1;
        (DtbGrid, int)? hit = null;
        // Holes have no selectable fruit. Hit-test the authored layers in reverse paint order.
        for (int i = Document.DtbGrids.Count - 1; i >= 0; i--)
        {
            var shape = Document.DtbGrids[i];
            if (shape.Fill is not { Mask: null } fill) continue;
            for (int j = fill.Contours.Count - 1; j >= 0; j--)
            {
                if (fill.Contours[j].Layer <= highest) continue;
                Flatten(fill.Contours[j], shapeLine);
                if (shapeLine.Count == 0) continue;
                bool inside = false;
                var a = Screen(shapeLine[^1]);
                foreach (var point in shapeLine)
                {
                    var b = Screen(point);
                    if (SegmentDistance(x, y, a.X, a.Y, b.X, b.Y) <= 4) { inside = true; break; }
                    if ((a.Y > y) != (b.Y > y) && a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y) > x) inside = !inside;
                    a = b;
                }
                if (inside) { highest = fill.Contours[j].Layer; hit = (shape, j); }
            }
        }
        return hit;
    }

    private bool PickDrawLayer(float x, float y)
    {
        if (DrawLayerAt(x, y) is not { } hit || SelectedShape() == hit.Shape) return false;
        if (FillingShape) ChangeTool(Tool.Select);
        SelectDtbGroup(hit.Shape.Group);
        StatusMessage = L.Get("aspire.curveHint");
        return true;
    }

    private bool InsertDrawAnchor(float x, float y)
    {
        if (!DrawLayerInput || notesLocked || shapeOperation != default || SelectedShape() is not { Fill.Mask: null }) return false;
        double nearest = 64, u = 0;
        FillContour? layer = null;
        int edge = -1;
        foreach (var frame in drawFrames)
        foreach (var contour in frame.Fill!.Contours)
        {
            var vertices = contour.Vertices;
            for (int j = 0; j < vertices.Count; j++)
            {
                var a = vertices[j]; var b = vertices[(j + 1) % vertices.Count].Point;
                int steps = a.Control.HasValue ? 32 : 1;
                var p = Screen(a.Point);
                for (int k = 1; k <= steps; k++)
                {
                    var q = Screen(EdgePoint(a, b, (double)k / steps));
                    double dx = q.X - p.X, dy = q.Y - p.Y;
                    double t = Math.Clamp(((x - p.X) * dx + (y - p.Y) * dy) / Math.Max(.001, dx * dx + dy * dy), 0, 1);
                    double sx = x - p.X - t * dx, sy = y - p.Y - t * dy;
                    if (sx * sx + sy * sy <= nearest)
                    {
                        nearest = sx * sx + sy * sy;
                        layer = contour; edge = j; u = (k - 1 + t) / steps;
                    }
                    p = q;
                }
            }
        }
        if (layer is null) return false;
        var points = layer.Vertices;
        var start = points[edge]; var end = points[(edge + 1) % points.Count].Point;
        if (Near(start.Point, x, y, 3) || Near(end, x, y, 3) || u is <= 0 or >= 1) return true;
        // De Casteljau subdivision changes only the controls. All sampled cells keep their IDs.
        var middle = new FillVertex(EdgePoint(start, end, u));
        if (start.Control is { } control)
        {
            start = start with { Control = MapPoint.Lerp(start.Point, control, u) };
            middle = middle with { Control = MapPoint.Lerp(control, end, u) };
        }
        Edit(L.Get("aspire.draw"), () =>
        {
            points[edge] = start;
            points.Insert(edge + 1, middle);
        });
        return true;
    }

    private bool DeleteDrawPart(float x, float y)
    {
        if (!DrawLayerInput || notesLocked || !plot.Contains(x, y)) return false;
        if (shapeOperation == default && SelectedShape() is { Fill.Mask: null })
        {
            float nearest = 64;
            DtbGrid? owner = null;
            int layer = -1, index = -1;
            foreach (var frame in drawFrames)
            for (int i = 0; i < frame.Fill!.Contours.Count; i++)
            {
                var points = frame.Fill.Contours[i].Vertices;
                for (int j = 0; j < points.Count; j++)
                {
                    float distance = PointerDistance(points[j].Point, x, y);
                    if (distance > nearest) continue;
                    nearest = distance; owner = frame; layer = i; index = j;
                }
            }
            if (owner is { } selected && GridElement(selected) is { } element)
            {
                if (selected.Fill!.Contours[layer].Vertices.Count <= 3) { StatusMessage = L.Get("aspire.minimum"); return true; }
                var copy = selected.DeepClone();
                var vertices = copy.Fill!.Contours[layer].Vertices;
                int previous = (index + vertices.Count - 1) % vertices.Count;
                var before = vertices[previous]; var removed = vertices[index];
                MapPoint? control = before.Control ?? removed.Control;
                if (before.Control is { } left && removed.Control is { } right)
                {
                    var axis = right - left; var delta = removed.Point - left;
                    double u = Math.Abs(axis.X) > Math.Abs(axis.TimeMs) ? delta.X / axis.X : delta.TimeMs / axis.TimeMs;
                    var end = vertices[(index + 1) % vertices.Count].Point;
                    control = MapPoint.Lerp(left, right, .5);
                    if (u is > .00001 and < .99999)
                    {
                        var merged = before.Point + (left - before.Point) * (1 / u);
                        var expected = MapPoint.Lerp(merged, end, u) - right;
                        if (Math.Abs(expected.X) + Math.Abs(expected.TimeMs) < .00001) control = merged;
                    }
                }
                vertices[previous] = before with { Control = control };
                vertices.RemoveAt(index);
                SampleShape(copy, element.Divisor);
                CommitAspirePlacement(replacement: element, shape: copy);
                return true;
            }
        }
        if (DrawLayerAt(x, y) is not { } hit) return false;
        EnsureDtbIndex();
        if (GridElement(hit.Shape) is not { } target) return true;
        var shape = hit.Shape.DeepClone();
        var contours = shape.Fill!.Contours;
        contours.RemoveAt(hit.Index);
        while (contours.Count > 0 && contours[0].Subtract) contours.RemoveAt(0);
        if (contours.Count == 0)
        {
            if (Edit(L.Get("aspire.draw"), () =>
            {
                Document.DtbGrids.Remove(hit.Shape);
                Document.Fruits.RemoveAll(f => f.Dtb?.Group == target.Group);
            }))
            {
                EnsureDtbIndex();
                if (drawFrames.Count == 0) Select(Guid.Empty);
                else SelectDtbGroup(drawFrames[0].Group);
            }
        }
        else
        {
            SampleShape(shape, target.Divisor);
            CommitAspirePlacement(replacement: target, shape: shape);
        }
        return true;
    }
}
