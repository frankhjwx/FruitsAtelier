using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record ShapeDrag(DtbElement Element, int Contour, int Vertex, bool Curve, int Corner)
    {
        public bool Moved;
    }

    private ShapeDrag? shapeDrag;
    private (Guid Group, int Sign) shapeOperation;
    private readonly List<MapPoint> shapeLine = [];

    private DtbGrid? SelectedShape()
    {
        if (tool != Tool.Select || IsOsuCanvas || AspirePlacement || SelectedDtb() is not { Kind: DtbKind.Shape } element)
            return null;
        return dtbFrames.GetValueOrDefault(element.Group);
    }

    private void ChangeShape(DtbGrid source, DtbElement element, bool pattern = false, bool toggleSnap = false,
        AspireMask? mask = null)
    {
        if (notesLocked || history.HasActiveTransaction || LegacyDropletRefreshBusy || SelectedShape() != source) return;
        var shape = source.DeepClone();
        var fill = shape.Fill!;
        bool combine = fill.Mask is null && drawFrames.Count > 1;
        if (combine)
        {
            // Keep legacy sampling origins until a shared setting explicitly resamples the drawing.
            foreach (var frame in drawFrames)
            {
                if (frame == source) continue;
                var other = frame.DeepClone();
                fill.Layer = Math.Min(fill.Layer, other.Fill!.Layer);
                fill.Contours.AddRange(other.Fill.Contours);
                shape.Hidden.AddRange(other.Hidden);
            }
            fill.Contours.Sort((a, b) => a.Layer.CompareTo(b.Layer));
        }
        if (mask is not null) fill.Mask = mask;
        else if (toggleSnap)
        {
            fill.SnapX = fill.SnapX > 0 ? 0 : gridSize;
            element = element with { Divisor = divisor };
        }
        else if (pattern)
        {
            fill.Triangles = !fill.Triangles;
            fill.PitchMs *= fill.Triangles ? Math.Sqrt(3) / 2 : 2 / Math.Sqrt(3);
        }
        else
        {
            double scale = element.Step / (double)GridElement(source)!.Step;
            fill.PitchX *= scale; fill.PitchMs *= scale;
        }
        SampleShape(shape, element.Divisor, centre: mask is null);
        CommitAspirePlacement(replacement: element, shape: shape, combineDraw: combine);
    }

    private int? ImageCornerAt(float x, float y)
    {
        if (shapeDrag is { Corner: > 0 } edit) return edit.Corner;
        if (drag != DragKind.None || notesLocked || LibraryVisible || ErrorVisible || MaskEditorVisible || menu >= 0
            || !plot.Contains(x, y) || SelectedShape() is not { Fill.Mask: not null } shape) return null;
        var r = GridFrame(shape);
        float left = Math.Abs(r.X - x), right = Math.Abs(r.Right - x);
        float top = Math.Abs(r.Y - y), bottom = Math.Abs(r.Bottom - y);
        if (Math.Min(left, right) > 8 || Math.Min(top, bottom) > 8) return null;
        return (left <= right ? 1 : 2) + (top <= bottom ? 0 : 2);
    }

    private bool TryBeginShapeEdit(float x, float y)
    {
        if (notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction
            || SelectedShape() is not { Fill: { } fill } source || GridElement(source) is not { } element) return false;
        int index = -1, vertex = -1, corner = 0;
        bool curve = false;
        bool region = shapeOperation.Group == source.Group;
        if (fill.Mask is not null)
        {
            if (ImageCornerAt(x, y) is not int handle) return false;
            corner = handle;
        }
        else if (!region)
        {
            double best = 8 * 8;
            foreach (var frame in drawFrames)
            for (int i = 0; i < frame.Fill!.Contours.Count; i++)
            {
                var vertices = frame.Fill.Contours[i].Vertices;
                for (int j = 0; j < vertices.Count; j++)
                {
                    Test(vertices[j].Point, false);
                    Test(EdgePoint(vertices[j], vertices[(j + 1) % vertices.Count].Point, .5), true);
                    void Test(MapPoint point, bool mid)
                    {
                        var p = Screen(point);
                        double d = (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y);
                        if (d > best) return;
                        best = d; index = i; vertex = j; curve = mid;
                        source = frame;
                    }
                }
            }
            if (index < 0 || GridElement(source) is not { } owner) return false;
            element = owner;
        }
        shapeDraft = source.DeepClone();
        if (region)
        {
            index = fill.Contours.Count;
            shapeDraft.Fill!.Contours.Add(new() { Layer = NextFillLayer(Document), Subtract = shapeOperation.Sign < 0 });
            aspireStroke.Add(AspirePoint(x, y));
        }
        shapeDrag = new(element, index, vertex, curve, corner);
        BeginErasePreview(shapeDraft, index);
        dragStartX = mouseX = x; dragStartY = mouseY = y;
        drag = DragKind.Aspire;
        return true;
    }

    private void MoveShape(float x, float y)
    {
        var edit = shapeDrag!;
        if (!edit.Moved && Math.Abs(x - dragStartX) + Math.Abs(y - dragStartY) < 2) return;
        edit.Moved = true;
        var source = dtbFrames[edit.Element.Group];
        var shape = shapeDraft!;
        var point = AspirePoint(x, y);
        if (edit.Corner > 0)
        {
            bool firstX = (edit.Corner is 1 or 3) == (source.Start.X < source.End.X);
            bool firstTime = (edit.Corner <= 2) == (source.Start.TimeMs > source.End.TimeMs);
            shape.Start = new(firstTime ? point.TimeMs : source.Start.TimeMs, firstX ? point.X : source.Start.X);
            shape.End = new(firstTime ? source.End.TimeMs : point.TimeMs, firstX ? source.End.X : point.X);
        }
        else
        {
            var contour = shape.Fill!.Contours[edit.Contour];
            if (edit.Vertex < 0)
            {
                var last = Screen(aspireStroke[^1]);
                if (Math.Abs(x - last.X) + Math.Abs(y - last.Y) < 2) return;
                AppendAspirePoint(point);
                SetOutline(contour);
            }
            else
            {
                var vertices = contour.Vertices;
                int i = edit.Vertex;
                var a = vertices[i];
                var b = vertices[(i + 1) % vertices.Count];
                // The round handle sits on the curve, halfway along the quadratic.
                vertices[i] = edit.Curve ? a with { Control = point * 2 - (a.Point + b.Point) * .5 }
                    : a with { Point = point };
            }
        }
        SampleShape(shape, edit.Element.Divisor, centre: edit.Corner > 0);
        UpdateErasePreview();
    }

    private void DrawSelectedShape(ICanvas c)
    {
        if (SelectedShape() is not { } selected) return;
        var shape = shapeDraft ?? selected;
        if (shapeDrag is { Moved: true })
        {
            float radius = CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512;
            foreach (var fruit in aspireFruits)
                if (!erasePreview.Hidden(shape, fruit)) DrawCandidate(fruit);
            foreach (var fruit in erasePreviewRestored) DrawCandidate(fruit);

            void DrawCandidate(MapPoint fruit)
            {
                var p = Screen(fruit);
                if (p.Y < plot.Y - radius || p.Y > plot.Bottom + radius) return;
                c.Circle(p.X, p.Y, radius, Accent, opacity: .35f);
                c.Circle(p.X, p.Y, 3, Foreground);
            }
        }
        if (shape.Fill!.Mask is not null)
        {
            var frame = GridFrame(shape);
            c.Stroke(frame, Accent, 1.5f);
            var hot = ImageCornerAt(mouseX, mouseY);
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect((i % 2 == 0 ? frame.X : frame.Right) - 4, (i < 2 ? frame.Y : frame.Bottom) - 4, 8, 8);
                c.Fill(r, hot == i + 1 ? Gold : Background, 1);
                c.Stroke(r, Foreground, 1.5f, 1);
            }
            return;
        }
        foreach (var frame in drawFrames)
        foreach (var contour in (shape.Group == frame.Group ? shape : frame).Fill!.Contours)
        {
            Flatten(contour, shapeLine);
            if (shapeLine.Count == 0) continue;
            uint colour = contour.Subtract ? Gold : Accent;
            var last = Screen(shapeLine[^1]);
            foreach (var point in shapeLine)
            {
                var p = Screen(point);
                c.Line(last.X, last.Y, p.X, p.Y, Background, 3);
                c.Line(last.X, last.Y, p.X, p.Y, colour, 1.5f);
                last = p;
            }
            if (shapeOperation != default) continue;
            var vertices = contour.Vertices;
            for (int i = 0; i < vertices.Count; i++)
            {
                var p = Screen(vertices[i].Point);
                var mid = Screen(EdgePoint(vertices[i], vertices[(i + 1) % vertices.Count].Point, .5));
                c.Fill(new(p.X - 4, p.Y - 4, 8, 8), Background, 1);
                c.Stroke(new(p.X - 4, p.Y - 4, 8, 8), colour, 2, 1);
                c.Circle(mid.X, mid.Y, 4, Background);
                c.Circle(mid.X, mid.Y, 4, Foreground, false, 1.5f);
            }
        }
    }
}
