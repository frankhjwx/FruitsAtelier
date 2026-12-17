using FruitsAtelier.App.Media;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private static AspireMask? ReadMask(StoryboardImageCache.Pixels? pixels)
    {
        if (pixels is not { Width: > 0, Height: > 0 }) return null;
        double scale = Math.Min(1, (double)AspireMask.MaxSide / Math.Max(pixels.Width, pixels.Height));
        int w = Math.Max(1, (int)Math.Round(pixels.Width * scale)), h = Math.Max(1, (int)Math.Round(pixels.Height * scale));
        var bgra = new byte[w * h * 4];
        bool transparency = false;
        var data = pixels.Data;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            int p = ((int)((y + .5) * pixels.Height / h) * pixels.Width + (int)((x + .5) * pixels.Width / w)) * 4;
            data.AsSpan(p, 4).CopyTo(bgra.AsSpan(i * 4));
            if (data[p + 3] < 128) transparency = true;
        }
        return new(w, h, bgra, new byte[w * h], transparency ? MaskChannel.Alpha : MaskChannel.Dark);
    }

    private Task<AspireMask?>? aspireImageTask;
    private AspireMask? aspireImage;
    private readonly List<double> fillIntersections = [];
    private readonly HashSet<(double Time, double X)> fillPositions = [];
    private const int FillLimit = 4096;
    private bool fillOverflow;

    private void ChooseAspireImage()
    {
        if (RequestMediaFile is null || DecodePaletteImage is not { } decode) return;
        var owner = history;
        RequestMediaFile(false, path =>
        {
            if (path is null || !ReferenceEquals(owner, history) || !AspireActive) return;
            ClearAspireBrush();
            ChangeTool(Tool.Select);
            Select(Guid.Empty);
            aspireBrush = AspireBrush.Image;
            aspireImageTask = Task.Run(() =>
            {
                try { return ReadMask(decode(path)); }
                catch (Exception) { return null; }
            });
        });
    }

    private void PumpAspireImage()
    {
        if (aspireImageTask is not { IsCompleted: true } task) return;
        aspireImageTask = null;
        if (task.GetAwaiter().GetResult() is { } mask) OpenMask(mask);
        else { ClearAspireBrush(); StatusMessage = L.Get("aspire.imageError"); }
    }

    private DtbGrid? shapeDraft;
    private readonly List<List<MapPoint>> fillPolygons = [];
    private readonly List<(double Start, double End)> fillSpans = [];
    private readonly List<double> fillColumns = [];
    private readonly List<bool> fillInside = [];

    private void FillAspireShape()
    {
        if (aspireStroke.Count < (aspireImage is null ? 3 : 2)) return;
        double msPerUnit = PlayfieldScale / pixelsPerMs;
        if (shapeDraft is null)
        {
            shapeDraft = new() { Group = Guid.NewGuid(), Fill = new()
            {
                Layer = NextFillLayer(Document), PitchMs = fillStep * msPerUnit * (triangular ? Math.Sqrt(3) / 2 : 1),
                PitchX = fillStep, SnapX = fillSnapped ? gridSize : 0, Triangles = triangular,
                Mask = aspireImage is null ? null : aspireImage with { Inverted = aspireImage.Inverted != invertMask }
            } };
            if (aspireImage is null) shapeDraft.Fill.Contours.Add(new() { Layer = shapeDraft.Fill.Layer });
        }
        if (aspireImage is { } mask)
        {
            var a = aspireStroke[0]; var b = aspireStroke[1];
            var centre = (a + b) * .5;
            double scale = Math.Min(Math.Abs(a.X - b.X) / mask.Width, Math.Abs(a.TimeMs - b.TimeMs) / (msPerUnit * mask.Height));
            var half = new MapPoint(mask.Height * msPerUnit, mask.Width) * (scale * .5);
            shapeDraft.Start = centre - half;
            shapeDraft.End = centre + half;
        }
        else SetOutline(shapeDraft.Fill!.Contours[0]);
        SampleShape(shapeDraft, divisor, centre: true);
    }

    private readonly Stack<(int Start, int End)> outlineRanges = [];

    private void SetOutline(FillContour contour)
    {
        var vertices = contour.Vertices;
        vertices.Clear();
        // Keep corners while collapsing nearly straight runs of pointer samples.
        outlineRanges.Clear();
        outlineRanges.Push((0, aspireStroke.Count - 1));
        while (outlineRanges.TryPop(out var range))
        {
            var a = Screen(aspireStroke[range.Start]); var b = Screen(aspireStroke[range.End]);
            double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Max(.001, dx * dx + dy * dy);
            int split = -1;
            double best = 9;
            for (int j = range.Start + 1; j < range.End; j++)
            {
                var p = Screen(aspireStroke[j]);
                double x = p.X - a.X, y = p.Y - a.Y;
                double u = Math.Clamp((x * dx + y * dy) / length, 0, 1);
                x -= u * dx; y -= u * dy;
                if (x * x + y * y > best) { best = x * x + y * y; split = j; }
            }
            if (split < 0) vertices.Add(new(aspireStroke[range.Start]));
            else { outlineRanges.Push((split, range.End)); outlineRanges.Push((range.Start, split)); }
        }
        var first = Screen(aspireStroke[0]); var last = Screen(aspireStroke[^1]);
        if (Math.Abs(first.X - last.X) + Math.Abs(first.Y - last.Y) >= 3) vertices.Add(new(aspireStroke[^1]));
    }

    private static MapPoint EdgePoint(FillVertex a, MapPoint b, double u) => a.Control is { } h
        ? MapPoint.Lerp(MapPoint.Lerp(a.Point, h, u), MapPoint.Lerp(h, b, u), u) : MapPoint.Lerp(a.Point, b, u);

    private static void Flatten(FillContour contour, List<MapPoint> points)
    {
        points.Clear();
        var vertices = contour.Vertices;
        for (int i = 0; i < vertices.Count; i++)
        {
            var a = vertices[i];
            points.Add(a.Point);
            if (a.Control is null) continue;
            var b = vertices[(i + 1) % vertices.Count].Point;
            for (int j = 1; j < 32; j++) points.Add(EdgePoint(a, b, j / 32d));
        }
    }

    private void SampleShape(DtbGrid shape, int subdivision, bool centre = false)
    {
        var fill = shape.Fill!;
        aspireFruits.Clear();
        fillPositions.Clear();
        fillSpans.Clear();
        fillOverflow = false;
        if (fill.Mask is null)
        {
            double x1 = double.MaxValue, x2 = double.MinValue, t1 = double.MaxValue, t2 = double.MinValue;
            for (int i = 0; i < fill.Contours.Count; i++)
            {
                var contour = fill.Contours[i];
                if (contour.Vertices.Count < 3) return;
                if (fillPolygons.Count == i) fillPolygons.Add([]);
                Flatten(contour, fillPolygons[i]);
                if (contour.Subtract) continue;
                double from = double.MaxValue, to = double.MinValue;
                foreach (var p in fillPolygons[i])
                {
                    x1 = Math.Min(x1, p.X); x2 = Math.Max(x2, p.X);
                    from = Math.Min(from, p.TimeMs); to = Math.Max(to, p.TimeMs);
                }
                t1 = Math.Min(t1, from); t2 = Math.Max(t2, to);
                fillSpans.Add((from, to));
            }
            shape.Start = new(t1, x1); shape.End = new(t2, x2);
        }
        double left = Math.Max(0, Math.Min(shape.Start.X, shape.End.X)), right = Math.Min(512, Math.Max(shape.Start.X, shape.End.X));
        double start = Math.Max(0, Math.Min(shape.Start.TimeMs, shape.End.TimeMs)), end = Math.Min(EditableDurationMs, Math.Max(shape.Start.TimeMs, shape.End.TimeMs));
        if (right <= left || end <= start) return;
        if (fill.Mask is not null) fillSpans.Add((start, end));
        if (fillSpans.Count > 1) fillSpans.Sort();
        var timing = fill.SnapX > 0 ? SnapTiming() : null;
        double pitch = fill.PitchMs;
        if (centre)
        {
            double count = Math.Max(1, Math.Round((end - start) / pitch));
            fill.Origin = new((start + end - (count - 1) * pitch) / 2, (left + right) / 2);
        }
        // Disconnected outlines can be minutes apart. Empty time between them consumes no rows.
        for (int i = 0; i < fillSpans.Count; i++)
        {
            var (from, to) = fillSpans[i];
            while (i + 1 < fillSpans.Count && fillSpans[i + 1].Start <= to)
                to = Math.Max(to, fillSpans[++i].End);
            from = Math.Max(from, start); to = Math.Min(to, end);
            if (to <= from) continue;
            if (timing is not null)
            {
                timing.FillGrid(from, to, subdivision, aspireGrid);
                if (aspireGrid.Count == 0) continue;
                if (centre) fill.Origin = new(aspireGrid[0].TimeMs, fill.Origin.X);
            }
            centre = false;
            SampleFillRows(shape, fill, subdivision, timing, left, right, from, to);
            if (fillOverflow) { aspireFruits.Clear(); return; }
        }
    }

    private void SampleFillRows(DtbGrid shape, AspireFill fill, int subdivision, TimingMap.Lookup? timing,
        double left, double right, double start, double end)
    {
        bool snapped = timing is not null;
        double pitch = fill.PitchMs;
        double first = Math.Ceiling((start - fill.Origin.TimeMs) / pitch - 1e-8);
        double rows = snapped ? aspireGrid.Count : Math.Floor((end - fill.Origin.TimeMs) / pitch + 1e-8) - first + 1;
        if (rows > FillLimit || (right - left) / fill.PitchX > FillLimit) { fillOverflow = true; return; }
        if (timing is not null && fill.Origin.TimeMs >= start && fill.Origin.TimeMs <= end)
            first = -aspireGrid.Count(line => line.TimeMs < fill.Origin.TimeMs - .001);
        else if (timing is not null)
        {
            var state = timing.At(aspireGrid[0].TimeMs);
            double reference = timing.At(fill.Origin.TimeMs).OffsetMs == state.OffsetMs ? fill.Origin.TimeMs : state.OffsetMs;
            first = Math.Round((aspireGrid[0].TimeMs - reference) * subdivision / state.BeatLengthMs);
        }
        for (int row = 0; row < rows; row++)
        {
            double t = snapped ? aspireGrid[row].TimeMs : fill.Origin.TimeMs + (first + row) * pitch;
            double origin = fill.Origin.X + (fill.Triangles && (row + first) % 2 != 0 ? fill.PitchX * .5 : 0);
            double x0 = origin - Math.Floor((origin - left) / fill.PitchX) * fill.PitchX;
            fillColumns.Clear(); fillInside.Clear();
            for (int i = 0; i <= FillLimit; i++)
            {
                double x = x0 + i * fill.PitchX;
                if (x > right) break;
                double px = snapped ? Math.Round(x / fill.SnapX, MidpointRounding.AwayFromZero) * fill.SnapX : x;
                if (px < left || px > right) continue;
                fillColumns.Add(px);
                fillInside.Add(fill.Mask is { } mask && mask.Contains((px - shape.Start.X) / (shape.End.X - shape.Start.X),
                    (shape.End.TimeMs - t) / (shape.End.TimeMs - shape.Start.TimeMs)));
            }
            for (int i = 0; i < fill.Contours.Count; i++)
            {
                if (fill.Contours[i].Subtract) continue;
                var polygon = fillPolygons[i];
                fillIntersections.Clear();
                var a = polygon[^1];
                foreach (var b in polygon)
                {
                    if ((a.TimeMs > t) != (b.TimeMs > t))
                        fillIntersections.Add(a.X + (t - a.TimeMs) * (b.X - a.X) / (b.TimeMs - a.TimeMs));
                    a = b;
                }
                fillIntersections.Sort();
                int crossing = 0;
                for (int col = 0; col < fillColumns.Count; col++)
                {
                    while (crossing < fillIntersections.Count && fillIntersections[crossing] <= fillColumns[col]) crossing++;
                    if (crossing % 2 != 0) fillInside[col] = true;
                }
            }
            for (int col = 0; col < fillColumns.Count; col++)
            {
                var point = new MapPoint(t, fillColumns[col]);
                if (!fillInside[col] || !fillPositions.Add(GridCell(point))) continue;
                if (aspireFruits.Count >= FillLimit) { fillOverflow = true; aspireFruits.Clear(); return; }
                aspireFruits.Add(point);
            }
        }
    }
}
