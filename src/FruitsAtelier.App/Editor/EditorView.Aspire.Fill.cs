using FruitsAtelier.App.Media;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record AspireMask(int Width, int Height, bool[] Inside)
    {
        public static AspireMask? Read(StoryboardImageCache.Pixels? pixels)
        {
            if (pixels is not { Width: > 0, Height: > 0 }) return null;
            var data = pixels.Data;
            var inside = new bool[pixels.Width * pixels.Height];
            bool alpha = false;
            for (int i = 3; i < data.Length; i += 4)
                if (data[i] < 128) { alpha = true; break; }
            for (int i = 0; i < inside.Length; i++)
            {
                int p = i * 4;
                inside[i] = alpha ? data[p + 3] >= 128
                    : 29 * data[p] + 150 * data[p + 1] + 77 * data[p + 2] < 128 * 256;
            }
            return new(pixels.Width, pixels.Height, inside);
        }

        public bool Contains(double u, double v) => Inside[Math.Clamp((int)(v * Height), 0, Height - 1) * Width
            + Math.Clamp((int)(u * Width), 0, Width - 1)];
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
                try { return AspireMask.Read(decode(path)); }
                catch (Exception) { return null; }
            });
        });
    }

    private void PumpAspireImage()
    {
        if (aspireImageTask is not { IsCompleted: true } task) return;
        aspireImageTask = null;
        aspireImage = task.GetAwaiter().GetResult();
        if (aspireImage is null) ClearAspireBrush();
        StatusMessage = L.Get(aspireImage is null ? "aspire.imageError" : "aspire.imageReady");
    }

    private void FillAspireShape()
    {
        fillPositions.Clear();
        fillOverflow = false;
        if (aspireStroke.Count < 2) return;
        double left = 512, right = 0, start = double.MaxValue, end = 0;
        foreach (var p in aspireStroke)
        {
            left = Math.Min(left, p.X); right = Math.Max(right, p.X);
            start = Math.Min(start, p.TimeMs); end = Math.Max(end, p.TimeMs);
        }
        if (right <= left || end <= start) return;
        double msPerUnit = PlayfieldScale / pixelsPerMs;
        if (aspireImage is { } mask)
        {
            double scale = Math.Min((right - left) / mask.Width, (end - start) / (msPerUnit * mask.Height));
            double dx = (right - left - mask.Width * scale) / 2;
            double dt = (end - start - mask.Height * scale * msPerUnit) / 2;
            left += dx; right -= dx; start += dt; end -= dt;
        }
        double step = fillStep * msPerUnit * (triangular ? Math.Sqrt(3) / 2 : 1);
        double rowCount = Math.Max(1, Math.Round((end - start) / step));
        if (rowCount > FillLimit) { fillOverflow = true; return; }
        double first = (start + end - (rowCount - 1) * step) / 2;
        var timing = fillSnapped && snap ? SnapTiming() : null;
        double lastTime = double.NegativeInfinity;
        int row = 0;
        for (int i = 0; i < rowCount; i++)
        {
            double t = first + i * step;
            if (timing is not null) t = timing.Snap(t, divisor);
            if (t < start || t > end || t == lastTime) continue;
            lastTime = t;
            if (aspireImage is null)
            {
                // Even-odd scan lines also handle concave and self-crossing outlines.
                fillIntersections.Clear();
                var a = aspireStroke[^1];
                foreach (var b in aspireStroke)
                {
                    if ((a.TimeMs > t) != (b.TimeMs > t))
                        fillIntersections.Add(a.X + (t - a.TimeMs) * (b.X - a.X) / (b.TimeMs - a.TimeMs));
                    a = b;
                }
                fillIntersections.Sort();
            }
            double origin = (left + right) / 2 + (triangular && row++ % 2 != 0 ? fillStep * .5 : 0);
            int crossing = 0;
            for (double x = origin - Math.Floor((origin - left) / fillStep) * fillStep; x <= right; x += fillStep)
            {
                double px = fillSnapped ? SnapX(x) : x;
                if (px < left || px > right) continue;
                if (aspireImage is { } image)
                {
                    if (image.Contains((px - left) / (right - left), (end - t) / (end - start)) == invertMask) continue;
                }
                else
                {
                    while (crossing < fillIntersections.Count && fillIntersections[crossing] <= px) crossing++;
                    if (crossing % 2 == 0) continue;
                }
                if (!fillPositions.Add((OsuBeatmapWriter.QuantizeTime(t), Math.Round(px, MidpointRounding.AwayFromZero)))) continue;
                if (aspireFruits.Count >= FillLimit) { fillOverflow = true; aspireFruits.Clear(); return; }
                aspireFruits.Add(new(t, px));
            }
        }
    }
}
