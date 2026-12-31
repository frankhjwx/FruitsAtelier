using System.Numerics;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    // osu!lazer compensates for historical mapping latency in the waveform's visual time only.
    private const double WaveformVisualOffsetMs = 20;

    public Func<string, byte[], CancellationToken, Task<AudioWaveform>>? RequestMemoryWaveform { get; set; }
    public Func<string, CancellationToken, Task<AudioWaveform>>? RequestWaveform { get; set; }
    private Task<AudioWaveform>? waveformTask;
    private CancellationTokenSource? waveformCancellation;
    private AudioWaveform? waveform;
    private string? waveformPath;
    private bool waveformFailed;
    private double waveformSpanMs = 10000;
    private object waveformIdentity = new();
    private Vector2[] waveformContour = [];
    private readonly List<BeatGridLine> waveformGrid = [];
    public bool WaveformNeedsRedraw => hitsoundingAuditionPath is not null || HitsoundingLibraryHoverNeedsRedraw || HitsoundingPageVisible && hitsoundingAudio.NeedsRedraw || hitsoundingImportTask is not null || hitsoundingResourcesChanged || TimingPageVisible && waveformTask is { IsCompleted: true };
    internal Rect WaveformBounds => new(16, 150, Math.Max(80, rightPanel.X - 32), Math.Max(100, TransportTop - 160));

    internal float WaveformGridTop => WaveformBounds.Y + WaveformBounds.Height * .34f;
    internal float WaveformRulerY => WaveformBounds.Y + WaveformBounds.Height * .66f;

    public void ReleaseWaveform()
    {
        waveformCancellation?.Cancel(); waveformCancellation?.Dispose(); waveformCancellation = null;
        if (waveformTask != null)
            _ = waveformTask.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        waveformTask = null; waveform = null; waveformPath = null;
    }

    private void DrawTimingWaveform(ICanvas c)
    {
        if (waveformPath != Document.AudioPath)
        {
            ReleaseWaveform();
            waveformCancellation = new(); waveformPath = Document.AudioPath;
            waveform = null; waveformFailed = false;
            waveformTask = string.IsNullOrWhiteSpace(waveformPath) ? null : RequestWaveform?.Invoke(waveformPath, waveformCancellation.Token);
        }
        if (waveformTask is { IsCompleted: true } task)
        {
            if (task.IsCompletedSuccessfully) { waveform = task.Result; waveformIdentity = new(); }
            else { _ = task.Exception; waveformFailed = !task.IsCanceled; }
            waveformTask = null;
        }
        objectTimeline = default;
        var r = WaveformBounds;
        zoomSlider = default;
        c.Fill(CanvasToolbarBounds, Chrome(0x1C2129, Panel));
        c.Text(L.Get("timing.waveform"), CanvasToolbarBounds.X + 12, 97, 14, Foreground, Math.Max(0, CanvasToolbarBounds.Width - 180));
        snapSlider = new(CanvasToolbarBounds.Right - 118, 88, 106, 29);
        c.Text(L.Get("ui.snap"), snapSlider.X - 40, 97, 11, Muted, 40);
        float snapStart = snapSlider.X + 7, snapEnd = snapSlider.Right - 31;
        c.Line(snapStart, 103, snapEnd, 103, Accent, 2);
        c.Circle(snapStart + Array.IndexOf(SnapDivisors, divisor) / (float)(SnapDivisors.Length - 1) * (snapEnd - snapStart), 103, 6, Accent);
        c.Text(L.Get("ui.snapDivisor", divisor), snapSlider.Right - 28, 97, 10, Foreground, 40);
        c.Fill(r, Background);
        double start = playhead - waveformSpanMs / 2, msPerPixel = waveformSpanMs / r.Width;
        float rulerY = WaveformRulerY;
        c.Clip(r);
        float gridTop = WaveformGridTop;
        if (waveform != null)
            DrawWaveformTiles(c, waveform, r, start + WaveformVisualOffsetMs, msPerPixel);
        else c.Text(L.Get(waveformFailed ? "timing.waveformError" : waveformTask != null ? "timing.waveformLoading" : "timing.waveformEmpty"),
            r.X + 16, r.Y + r.Height / 2 + 20, 13, Muted, r.Width - 32);
        renderedTiming!.FillGrid(Math.Max(0, start), start + waveformSpanMs, divisor, waveformGrid);
        foreach (var tick in waveformGrid)
        {
            float x = r.X + (float)((tick.TimeMs - start) / msPerPixel);
            var style = GridStyle(tick);
            float width = tick.IsMeasure ? 3 : tick.IsBeat ? 1 : style.Width;
            float opacity = tick.IsMeasure ? .85f : tick.IsBeat ? .3f : .55f;
            c.Line(x, gridTop, x, rulerY, style.Color, width, opacity);
        }
        c.Stroke(new(r.X, gridTop, r.Width, rulerY - gridTop), Grid);
        double step = Math.Pow(10, Math.Floor(Math.Log10(waveformSpanMs / 8)));
        if (waveformSpanMs / step > 16) step *= 5;
        foreach (var tick in waveformGrid)
        {
            float x = r.X + (float)((tick.TimeMs - start) / msPerPixel);
            var style = GridStyle(tick);
            float height = tick.IsMeasure ? 28 : style.Height;
            float width = tick.IsMeasure ? 3 : tick.IsBeat ? 1.25f : style.Width;
            float opacity = tick.IsMeasure ? 1 : tick.IsBeat ? .6f : .75f;
            c.Line(x, rulerY - height, x, rulerY, style.Color, width, opacity);
        }
        c.Line(r.X, rulerY, r.Right, rulerY, Grid);
        for (double time = Math.Max(0, Math.Ceiling(start / step) * step); time < start + waveformSpanMs; time += step)
        {
            float x = r.X + (float)((time - start) / msPerPixel);
            c.Text(Time(time), x + 3, rulerY + 6, 10, Muted, 80);
        }
        Span<float> labelRights = stackalloc float[4];
        labelRights.Fill(r.X);
        foreach (var point in displayedTiming)
        {
            if (point.TimeMs < start || point.TimeMs > start + waveformSpanMs) continue;
            float x = r.X + (float)((point.TimeMs - start) / msPerPixel);
            if (!point.Uninherited)
            {
                if (showTimingSv) DrawTimingMarker(c, point, x, gridTop, rulerY, .8f);
                continue;
            }
            string label = TimingN(60000 / TimingMap.EffectiveBeatLength(point.BeatLengthMs)) + " BPM";
            float labelWidth = Math.Min(r.Width - 1, c.MeasureText(label, 12));
            float labelX = Math.Clamp(x + 5, r.X, r.Right - labelWidth - 1);
            int row = 0;
            while (row < labelRights.Length && labelX < labelRights[row]) row++;
            if (row == labelRights.Length)
            {
                row = 0;
                for (int i = 1; i < labelRights.Length; i++)
                    if (labelRights[i] < labelRights[row]) row = i;
            }
            float labelY = gridTop - 24 - row * 18;
            c.Line(x, labelY + 22, x, rulerY, Error, opacity: .75f);
            c.Text(label, labelX, labelY, 12, Error, labelWidth + 1);
            labelRights[row] = Math.Max(labelRights[row], labelX + labelWidth + 8);
        }
        float head = r.X + r.Width / 2;
        c.Line(head, gridTop - 6, head, rulerY + 24, Background, 4, .6f);
        c.Line(head, gridTop - 6, head, rulerY + 24, Accent, 2, .85f);
        c.Text(Time(playhead), head + 5, rulerY + 26, 12, Foreground, 110);
        c.Unclip();
    }

    private void DrawWaveformTiles(ICanvas c, AudioWaveform audio, Rect r, double start, double msPerPixel)
    {
        const int width = 128;
        double span = width * msPerPixel;
        int first = Math.Max(0, (int)Math.Floor(start / span));
        double end = Math.Min(audio.DurationMs, start + waveformSpanMs);
        for (int tile = first; tile * span < end; tile++)
        {
            double time = tile * span;
            // Overlap the transparent tiles to cover fractional-pixel edges during scrolling.
            var bounds = new Rect(r.X + (float)((time - start) / msPerPixel), WaveformGridTop, width + 1, r.Height * .32f);
            c.CachedPreview((waveformIdentity, tile, msPerPixel, Accent), bounds,
                (canvas, local) => DrawWaveformEnvelope(canvas, audio, local, time, msPerPixel));
        }
    }

    private void DrawWaveformEnvelope(ICanvas c, AudioWaveform audio, Rect r, double start, double msPerPixel)
    {
        // Group whole bins on the audio timeline so scrolling only translates the contour.
        int bins = Math.Max(1, (int)Math.Round(msPerPixel / (2 * audio.BinMs)));
        double step = bins * audio.BinMs;
        int first = Math.Max(0, (int)Math.Floor(start / step - .5));
        int finalIndex = (int)Math.Ceiling(audio.DurationMs / step) - 1;
        int last = Math.Min(finalIndex, (int)Math.Ceiling((start + r.Width * msPerPixel) / step - .5));
        int count = last - first + 1;
        if (count <= 0) return;
        // At two points per pixel a centred Gaussian (sigma 2) suppresses shimmer during scrolling.
        // Read across tile boundaries so the same peak has the same height on both sides.
        ReadOnlySpan<float> weights = bins == 1 ? [1f] :
            [.19967563f, .17621312f, .12110939f, .06482519f, .02702316f, .00877313f, .00221820f];
        int radius = weights.Length - 1;
        Span<Vector2> ranges = stackalloc Vector2[count + radius * 2];
        for (int i = 0; i < ranges.Length; i++)
        {
            int index = Math.Clamp(first + i - radius, 0, finalIndex);
            var (min, max) = audio.BinRange(index * bins, (index + 1) * bins);
            ranges[i] = new(min, max);
        }
        if (waveformContour.Length < count * 2) waveformContour = new Vector2[count * 2];
        var contour = waveformContour.AsSpan(0, count * 2);
        float center = r.Y + r.Height / 2, amplitude = r.Height / 2 - .4f;
        for (int i = 0; i < count; i++)
        {
            int index = first + i;
            int mid = i + radius;
            var range = ranges[mid] * weights[0];
            for (int j = 1; j <= radius; j++)
                range += (ranges[mid - j] + ranges[mid + j]) * weights[j];
            float x = r.X + (float)(((index + .5) * step - start) / msPerPixel);
            contour[i] = new(x, center - range.Y * amplitude - .4f);
            contour[^(i + 1)] = new(x, center - range.X * amplitude + .4f);
        }
        c.FillWaveform(contour, Accent);
    }

    private void TimingWaveformPointer(float x, float y, int button)
    {
        if (button != 0 || AudioLoading) return;
        var r = WaveformBounds;
        double time = playhead + (x - r.X - r.Width / 2) / r.Width * waveformSpanMs;
        var nearest = displayedTiming.Where(p => showTimingSv || p.Uninherited)
            .MinBy(p => Math.Abs(p.TimeMs - time));
        if (nearest != null && Math.Abs(nearest.TimeMs - time) * r.Width / waveformSpanMs <= 7)
        {
            int index = Array.IndexOf(displayedTiming, nearest);
            OpenTimingSetup(); timingSelected.Clear(); timingSelected.Add(index); timingAnchor = timingCursor = index;
            timingScroll = Math.Max(0, Array.FindIndex(VisibleTimingEntries(), e => e.Id == index) - 3);
        }
        else SeekTo(Math.Clamp(time, 0, TimelineDurationMs));
    }
}
