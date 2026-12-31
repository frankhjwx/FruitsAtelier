using System.Numerics;
using System.Runtime.InteropServices;
using FruitsAtelier.App.Editor;
using Microsoft.Win32.SafeHandles;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;
using Vortice.WIC;
using DRect = Vortice.Mathematics.Rect;
using PixelFormat = Vortice.DCommon.PixelFormat;

namespace FruitsAtelier.App.Rendering;

public sealed partial class D2DCanvas : ICanvas, IDisposable
{
    internal EditorPerformanceMetrics? Performance { get; init; }
    private readonly Audio.AudioDiagnosticLog? displayDiagnostics;
    internal bool? DiagnosticImmediatePresentation { get; }
    private double nextDisplaySampleMs, frameBeganMs;
    private long diagnosticFrame, lastSubmittedInput;
    private Core.CatchTestplayFrame? diagnosticTestplay;
    private object? diagnosticAudio;
    private bool forceDisplaySample, lastDiagnosticPlaying;
    private double lastDiagnosticPosition, previousFrameBeganMs, maximumFrameGapMs;
    private long skippedFrames;
    private readonly record struct SubmittedFrame(uint Count, long Frame, double BeganMs, double SubmittedMs);
    private readonly SubmittedFrame[] submittedFrames = new SubmittedFrame[512];
    private ID3D11Device? device;
    private ID3D11DeviceContext? immediateContext;
    private IDXGISwapChain1? swapChain;
    private const SwapChainFlags baseFlags = SwapChainFlags.FrameLatencyWaitableObject;
    private SwapChainFlags chainFlags = baseFlags;
    private bool tearingRejected;
    private SafeWaitHandle? frameReady;
    private readonly nint[] frameWaitHandles = new nint[1];
    private bool frameAcquired;
    private bool drawing;
    private ID2D1Factory1? factory;
    private ID2D1Device? drawingDevice;
    private ID2D1DeviceContext? context;
    private ID2D1Bitmap1? target;
    private IDWriteFactory? textFactory;
    private IWICImagingFactory? imagingFactory;
    private ID2D1SolidColorBrush? solidBrush;
    private ID2D1StrokeStyle? roundPathStroke;
    private readonly Dictionary<IReadOnlyList<Vector2>, ID2D1PathGeometry> pathGeometries = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<IReadOnlyList<Vector2>> pathGeometryOrder = new();
    private readonly Dictionary<(IReadOnlyList<Vector2> Points, float Diameter), (ID2D1CommandList Mask, DRect Bounds)> sliderBorders = [];
    private readonly Queue<(IReadOnlyList<Vector2> Points, float Diameter)> sliderBorderOrder = new();
    private readonly Dictionary<(float, bool, bool), IDWriteTextFormat> formats = [];
    private readonly Queue<(float, bool, bool)> formatOrder = new();
    internal int CachedTextFormatCount => formats.Count;
    internal const int TextFormatLimit = 128;
    private readonly record struct TextLayoutKey(string Text, float Size, float Width, float Height, bool Bold, bool Italic);
    private sealed record CachedTextLayout(IDWriteTextLayout Layout)
    {
        public long Used { get; set; }
    }
    private readonly Dictionary<TextLayoutKey, CachedTextLayout> textLayouts = [];
    private long textLayoutClock;
    internal int CachedTextLayoutCount => textLayouts.Count;
    internal int TextLayoutBuildCount { get; private set; }
    internal const int TextLayoutLimit = 256;
    private readonly Dictionary<ImageKey, CachedImage> images = [];
    private readonly HashSet<ImageKey> failedImages = [];
    private readonly Dictionary<string, (long Version, long Length)> imageVersions = new(StringComparer.OrdinalIgnoreCase);
    private long imageBytes;
    private sealed record ThumbnailPixels(uint Width, uint Height, byte[] Pixels);
    private readonly ThumbnailCache<ThumbnailPixels> thumbnails = new(LoadThumbnail);
    private readonly Dictionary<string, (ThumbnailPixels Pixels, ID2D1Bitmap1 Bitmap, long Used)> thumbnailImages = [];
    private long thumbnailClock;
    private const long imageCacheLimit = 64 * 1024 * 1024;
    private readonly string bookmarkToolbarPath = Path.Combine(AppContext.BaseDirectory, "assets", "icons", "bookmarks", "toolbar-panel.png");
    private (ImageKey Key, CachedImage Image)? bookmarkToolbar;
    private (ImageKey Key, CachedImage Image)? beatmapBackground;
    private long imageClock;
    private readonly record struct ImageKey(string Path, uint Tint, long Version, long Length);
    private sealed record CachedImage(ID2D1Bitmap1 Bitmap, int Width, int Height)
    {
        public long Used { get; set; }
    }
    private int width, height, clipDepth;
    private float dpi;
    public string AdapterName { get; private set; } = "";
    public int LoadedImageCount => images.Count + (bookmarkToolbar.HasValue ? 1 : 0);
    internal int ImageDecodeCount { get; private set; }

    public D2DCanvas(nint hwnd, int width, int height, float dpi)
    {
        string? presentation = Environment.GetEnvironmentVariable("FRUITSATELIER_DISPLAY_PROFILE");
        if (Audio.AudioDiagnosticLog.Requested && (presentation is "vsync" or "immediate" || Audio.AudioDiagnosticCapture.Frames))
        {
            displayDiagnostics = new Audio.AudioDiagnosticLog();
            DiagnosticImmediatePresentation = presentation == "immediate" ? true : presentation == "vsync" ? false : null;
        }
        try
        {
            D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport,
                [Vortice.Direct3D.FeatureLevel.Level_11_0], out device, out immediateContext).CheckError();
            using var dxgiDevice = device!.QueryInterface<IDXGIDevice>();
            using var adapter = dxgiDevice.GetAdapter();
            AdapterName = adapter.Description.Description;
            if (hwnd != 0)
            {
                using var dxgiFactory = DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);
                CreateChain(dxgiFactory, hwnd, width, height);
                dxgiFactory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAltEnter);
            }
            factory = D2D1.D2D1CreateFactory<ID2D1Factory1>(Vortice.Direct2D1.FactoryType.SingleThreaded);
            drawingDevice = factory.CreateDevice(dxgiDevice);
            context = drawingDevice.CreateDeviceContext(DeviceContextOptions.None);
            textFactory = DWrite.DWriteCreateFactory<IDWriteFactory>();
            if (hwnd == 0) CreateRecordingTarget(width, height);
            else Resize(width, height, dpi);
            displayDiagnostics?.Write("displayConfiguration", new { presentation, AdapterName,
                bufferCount = 2, maximumFrameLatency = 1, width, height, dpi });
        }
        catch { Dispose(); throw; }
    }

    private void CreateChain(IDXGIFactory2 dxgiFactory, nint hwnd, int width, int height)
    {
        swapChain = dxgiFactory.CreateSwapChainForHwnd(device!, hwnd, new SwapChainDescription1
        {
            Width = (uint)width, Height = (uint)height, Format = Format.B8G8R8A8_UNorm,
            BufferCount = 2, BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0), SwapEffect = SwapEffect.FlipDiscard,
            Scaling = Scaling.Stretch, AlphaMode = AlphaMode.Ignore, Flags = chainFlags
        });
        using var latencyChain = swapChain.QueryInterface<IDXGISwapChain2>();
        latencyChain.MaximumFrameLatency = 1;
        frameReady = new(latencyChain.FrameLatencyWaitableObject, ownsHandle: true);
    }

    internal bool ConfigureTearing(nint hwnd, bool requested)
    {
        bool enable = requested && !tearingRejected;
        if (enable == chainFlags.HasFlag(SwapChainFlags.AllowTearing)) return enable;
        using var factory = DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);
        if (enable)
        {
            try
            {
                using var caps = factory.QueryInterfaceOrNull<IDXGIFactory5>();
                if (caps?.PresentAllowTearing != true)
                {
                    tearingRejected = true;
                    AppLog.Write("Testplay: DXGI tearing unavailable, using regular presentation.");
                    return false;
                }
            }
            catch (Exception error)
            {
                tearingRejected = true;
                AppLog.Write($"Testplay DXGI capability fallback: {error.Message}");
                return false;
            }
        }
        // ALLOW_TEARING is fixed at creation. Keep the Direct2D device and its caches across switches.
        int w = width, h = height;
        void Replace(SwapChainFlags flags)
        {
            context!.Target = null;
            target?.Dispose(); target = null;
            frameReady?.Dispose(); frameReady = null; frameAcquired = false;
            swapChain?.Dispose(); swapChain = null;
            immediateContext!.Flush();
            chainFlags = flags;
            CreateChain(factory, hwnd, w, h);
            factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAltEnter);
            width = height = 0;
            Resize(w, h, dpi);
        }
        try { Replace(enable ? baseFlags | SwapChainFlags.AllowTearing : baseFlags); }
        catch (Exception error) when (enable)
        {
            tearingRejected = true;
            AppLog.Write($"Testplay DXGI chain fallback: {error.Message}");
            Replace(baseFlags);
            return false;
        }
        return enable;
    }

    public void Resize(int newWidth, int newHeight, float newDpi)
    {
        if (newWidth <= 0 || newHeight <= 0) return;
        if (width == newWidth && height == newHeight && dpi == newDpi) return;
        // Back-buffer references must be released before DXGI can resize it.
        context!.Target = null;
        target?.Dispose(); target = null;
        swapChain!.ResizeBuffers(2, (uint)newWidth, (uint)newHeight, Format.B8G8R8A8_UNorm, chainFlags).CheckError();
        width = newWidth; height = newHeight; dpi = newDpi;
        if (displayDiagnostics is not null)
        {
            Array.Clear(submittedFrames);
            displayDiagnostics.Write("displayResize", new { width, height, dpi });
        }
        using var surface = swapChain.GetBuffer<IDXGISurface>(0);
        target = context.CreateBitmapFromDxgiSurface(surface,
            new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Ignore),
                dpi, dpi, BitmapOptions.Target | BitmapOptions.CannotDraw));
        context.Target = target;
        context.SetDpi(dpi, dpi);
        context.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
    }

    public void Begin()
    {
        storyboardUploadBytes = 0; StoryboardDrawCalls = 0; StoryboardSprites = 0;
        storyboardPendingUpload = false; storyboardRevision = storyboardPixels?.Revision ?? 0;
        videoFrameRequested = false;
        if (displayDiagnostics is not null)
        {
            frameBeganMs = Audio.AudioDiagnosticLog.NowMs;
            if (previousFrameBeganMs != 0) maximumFrameGapMs = Math.Max(maximumFrameGapMs, frameBeganMs - previousFrameBeganMs);
            previousFrameBeganMs = frameBeganMs;
            diagnosticFrame++;
            diagnosticAudio = null; diagnosticTestplay = null;
        }
        context!.BeginDraw();
        drawing = true;
        context.Clear(new Color4(0.07f, 0.085f, 0.11f, 1));
        clipDepth = 0;
        imageVersions.Clear();
        BeginSliderRasterFrame();
    }

    public bool WaitForFrameOrInput()
    {
        if (frameAcquired || frameReady is null || frameReady.IsInvalid) return true;
        frameWaitHandles[0] = frameReady.DangerousGetHandle();
        uint result = MsgWaitForMultipleObjectsEx(1, frameWaitHandles, 100, 0x04FF, 0x0004);
        if (result == uint.MaxValue) throw new System.ComponentModel.Win32Exception();
        // The wait consumes an auto-reset signal. Preserve it for the following WM_PAINT.
        return frameAcquired = result == 0;
    }
    public bool TryAcquireFrame()
    {
        if (frameAcquired) { frameAcquired = false; return true; }
        bool ready = frameReady is null || frameReady.IsInvalid || WaitForSingleObject(frameReady, 0) == 0;
        if (!ready && displayDiagnostics is not null) skippedFrames++;
        return ready;
    }
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint MsgWaitForMultipleObjectsEx(uint count, nint[] handles, uint milliseconds, uint wakeMask, uint flags);
    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

    public bool End(bool lowLatency = false, Action? capture = null, bool allowTearing = false)
    {
        frameAcquired = false;
        while (clipDepth > 0) Unclip();
        drawing = false;
        long drawStart = Performance?.Start() ?? 0;
        context!.EndDraw().CheckError();
        Performance?.End(EditorPerformanceStage.EndDraw, drawStart);
        capture?.Invoke();
        double submitBeganMs = displayDiagnostics is null ? 0 : Audio.AudioDiagnosticLog.NowMs;
        long presentStart = Performance?.Start() ?? 0;
        bool tear = lowLatency && allowTearing && !tearingRejected && (chainFlags & SwapChainFlags.AllowTearing) != 0;
        var flags = lowLatency ? PresentFlags.DoNotWait : PresentFlags.None;
        var result = swapChain!.Present(lowLatency ? 0u : 1u, tear ? flags | PresentFlags.AllowTearing : flags);
        if (tear && result.Failure && result != Vortice.DXGI.ResultCode.WasStillDrawing)
        {
            tearingRejected = true;
            AppLog.Write($"Testplay DXGI present fallback: {result.Code:X8}");
            result = swapChain.Present(0, flags);
        }
        Performance?.End(EditorPerformanceStage.Present, presentStart);
        if (result != Vortice.DXGI.ResultCode.WasStillDrawing) result.CheckError();
        if (displayDiagnostics is not null)
        {
            double sampledMs = Audio.AudioDiagnosticLog.NowMs;
            try
            {
                uint lastSubmitted = swapChain.LastPresentCount;
                if (diagnosticTestplay is { InputTimestamp: > 0 } frame && frame.InputTimestamp != lastSubmittedInput &&
                    result != Vortice.DXGI.ResultCode.WasStillDrawing)
                {
                    lastSubmittedInput = frame.InputTimestamp;
                    double ticksPerMs = System.Diagnostics.Stopwatch.Frequency / 1000d;
                    displayDiagnostics.Write("testplayInput", new { diagnosticFrame, lastSubmitted, frame.X,
                        inputToSnapshotMs = (frame.SnapshotTimestamp - frame.InputTimestamp) / ticksPerMs,
                        inputToSubmitMs = sampledMs - frame.InputTimestamp / ticksPerMs });
                }
                if (result == Vortice.DXGI.ResultCode.WasStillDrawing) skippedFrames++;
                else submittedFrames[lastSubmitted % submittedFrames.Length] = new(lastSubmitted, diagnosticFrame, frameBeganMs, sampledMs);
                if (!forceDisplaySample && sampledMs < nextDisplaySampleMs) return result != Vortice.DXGI.ResultCode.WasStillDrawing;
                forceDisplaySample = false;
                nextDisplaySampleMs = sampledMs + 250;
                var statisticsResult = swapChain.GetFrameStatistics(out var statistics);
                var reported = submittedFrames[statistics.PresentCount % submittedFrames.Length];
                bool matched = statisticsResult.Success && reported.Frame != 0 && reported.Count == statistics.PresentCount;
                displayDiagnostics.Write("displayFrame", new { diagnosticFrame, frameBeganMs, sampledMs,
                    submitBeganMs, submitDurationMs = sampledMs - submitBeganMs, maximumFrameGapMs, skippedFrames,
                    submitResult = result.Code, lowLatency, diagnosticAudio, lastSubmitted,
                    statisticsResult = statisticsResult.Code, statistics.PresentCount, statistics.PresentRefreshCount,
                    statistics.SyncRefreshCount, syncQpcMs = statistics.SyncQPCTime * 1000d / System.Diagnostics.Stopwatch.Frequency,
                    reportedFrame = matched ? reported.Frame : (long?)null,
                    reportedFrameAgeAtSampleMs = matched ? sampledMs - reported.BeganMs : (double?)null,
                    reportedSubmitMs = matched ? reported.SubmittedMs : (double?)null });
                maximumFrameGapMs = 0;
            }
            catch (Exception ex) { displayDiagnostics.Write("displayStatisticsFailed", new { ex.HResult, type = ex.GetType().Name }); }
        }
        return result != Vortice.DXGI.ResultCode.WasStillDrawing;
    }

    internal void DrawDisplayDiagnostics(double playheadMs, Audio.AudioState audio,
        Core.CatchTestplayFrame? snapshot = null, double rate = 1)
    {
        if (displayDiagnostics is null) return;
        if (lastDiagnosticPlaying != audio.IsPlaying || Math.Abs(playheadMs - lastDiagnosticPosition) > 100)
            forceDisplaySample = true;
        lastDiagnosticPlaying = audio.IsPlaying;
        lastDiagnosticPosition = playheadMs;
        diagnosticTestplay = snapshot;
        double elapsed = Audio.AudioDiagnosticLog.NowMs - audio.PositionTimestampMs;
        diagnosticAudio = new { playheadMs, audio.PositionMs, audio.PositionTimestampMs,
            testplayLeadMs = snapshot is not null && audio.IsPlaying && rate > 0
                ? (snapshot.TimeMs - audio.PositionMs) / rate - elapsed : (double?)null,
            audio.IsPlaying, audio.OutputBufferAheadMs,
            frameSampleAgeMs = audio.PositionTimestampMs > 0 ? frameBeganMs - audio.PositionTimestampMs : (double?)null };
        float y = Math.Min(height * 96 / dpi - 24, height * 96 / dpi - 65 + 50 * 96 / dpi);
        Fill(new(8, y, 650, 24), 0x101010);
        Text(FormattableString.Invariant($"F {diagnosticFrame}  QPC {frameBeganMs:F1}  MAP {playheadMs:F1}  {(audio.IsPlaying ? "PLAY" : "PAUSE")}"),
            14, y + 4, 14, 0xFFFFFF, 640);
    }

    internal void AbortDraw()
    {
        if (!drawing) return;
        drawing = false;
        while (clipDepth > 0) Unclip();
        // EndDraw closes the batch even on failure; an abandoned frame must not be presented.
        context!.EndDraw();
    }

    private ID2D1SolidColorBrush Brush(uint color, float opacity = 1)
    {
        var value = new Color4(((color >> 16) & 255) / 255f, ((color >> 8) & 255) / 255f, (color & 255) / 255f, 1);
        solidBrush ??= context!.CreateSolidColorBrush(value);
        solidBrush.Color = value;
        solidBrush.Opacity = opacity;
        return solidBrush;
    }

    private static DRect Convert(Rect r) => new(r.X, r.Y, Math.Max(0, r.Width), Math.Max(0, r.Height));
    public void Fill(Rect r, uint color, float radius = 0, float opacity = 1)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        if (radius > 0) context!.FillRoundedRectangle(new RoundedRectangle(new System.Drawing.RectangleF(r.X, r.Y, r.Width, r.Height), radius, radius), Brush(color, opacity));
        else context!.FillRectangle(Convert(r), Brush(color, opacity));
    }
    private ID2D1RadialGradientBrush? flashlightBrush;
    public void Flashlight(Rect bounds, float x, float y, float radius)
    {
        if (radius <= 0) return;
        if (flashlightBrush is null)
        {
            var stops = new GradientStop[34];
            stops[0] = new() { Position = 0, Color = new Color4(0, 0, 0, 0) };
            for (int i = 0; i <= 32; i++)
            {
                float t = i / 32f;
                stops[i + 1] = new() { Position = (1 + .4f * t) / 1.4f, Color = new Color4(0, 0, 0, t * t * (3 - 2 * t)) };
            }
            using var collection = context!.CreateGradientStopCollection(stops, Gamma.StandardRgb, ExtendMode.Clamp);
            flashlightBrush = context.CreateRadialGradientBrush(new RadialGradientBrushProperties
                { Center = new(x, y), RadiusX = radius * 1.4f, RadiusY = radius * 1.4f }, collection);
        }
        flashlightBrush.Center = new(x, y);
        flashlightBrush.RadiusX = flashlightBrush.RadiusY = radius * 1.4f;
        context!.FillRectangle(Convert(bounds), flashlightBrush);
    }
    public void Stroke(Rect r, uint color, float width = 1, float radius = 0)
        => StrokeOpacity(r, color, width, radius, 1);
    public void StrokeOpacity(Rect r, uint color, float width, float radius, float opacity)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        if (radius > 0) context!.DrawRoundedRectangle(new RoundedRectangle(new System.Drawing.RectangleF(r.X, r.Y, r.Width, r.Height), radius, radius), Brush(color, opacity), width);
        else context!.DrawRectangle(Convert(r), Brush(color, opacity), width);
    }
    public void Line(float x1, float y1, float x2, float y2, uint color, float width = 1, float opacity = 1)
        => context!.DrawLine(new Vector2(x1, y1), new Vector2(x2, y2), Brush(color, opacity), width);

    public void FillWaveform(ReadOnlySpan<Vector2> contour, uint color)
    {
        using var path = factory!.CreatePathGeometry();
        using (var sink = path.Open())
        {
            sink.BeginFigure(contour[0], FigureBegin.Filled);
            foreach (var point in contour[1..]) sink.AddLine(point);
            sink.EndFigure(FigureEnd.Closed);
            sink.Close();
        }
        context!.FillGeometry(path, Brush(color));
    }

    private readonly Dictionary<uint, ID2D1LinearGradientBrush> lineGradients = [];
    public void GradientLine(Vector2 start, Vector2 end, Vector2? control, uint color, float width, float opacity)
    {
        if (!lineGradients.TryGetValue(color, out var brush))
        {
            if (lineGradients.Count >= 16) ClearLineGradients();
            Color4 Stop(float alpha) => new(((color >> 16) & 255) / 255f, ((color >> 8) & 255) / 255f, (color & 255) / 255f, alpha);
            GradientStop[] stops = [new() { Position = 0, Color = Stop(ICanvas.GradientStart) }, new() { Position = 1, Color = Stop(1) }];
            using var collection = context!.CreateGradientStopCollection(stops, Gamma.StandardRgb, ExtendMode.Clamp);
            brush = context.CreateLinearGradientBrush(new LinearGradientBrushProperties { StartPoint = start, EndPoint = end }, collection);
            lineGradients.Add(color, brush);
        }
        brush.StartPoint = start;
        brush.EndPoint = end;
        brush.Opacity = opacity;
        if (control is not { } bend) { context!.DrawLine(start, end, brush, width); return; }
        using var path = factory!.CreatePathGeometry();
        using (var sink = path.Open())
        {
            sink.BeginFigure(start, FigureBegin.Hollow);
            sink.AddQuadraticBezier(new QuadraticBezierSegment { Point1 = bend, Point2 = end });
            sink.EndFigure(FigureEnd.Open);
            sink.Close();
        }
        context!.DrawGeometry(path, brush, width);
    }
    private void ClearLineGradients()
    {
        foreach (var brush in lineGradients.Values) brush.Dispose();
        lineGradients.Clear();
    }

    public void Polyline(IReadOnlyList<Vector2> points, float x, float y, float scale, uint color, float width, float opacity)
    {
        if (points.Count < 2 || scale <= 0 || opacity <= 0) return;
        var geometry = PolylineGeometry(points);
        var previous = context!.Transform;
        try
        {
            context.Transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(x, y) * previous;
            context.DrawGeometry(geometry, Brush(color, opacity), width / scale, roundPathStroke);
        }
        finally { context.Transform = previous; }
    }
    private ID2D1PathGeometry PolylineGeometry(IReadOnlyList<Vector2> points)
    {
        if (!pathGeometries.TryGetValue(points, out var geometry))
        {
            if (pathGeometries.Count >= 128)
            {
                var oldest = pathGeometryOrder.Dequeue(); pathGeometries[oldest].Dispose(); pathGeometries.Remove(oldest);
            }
            geometry = factory!.CreatePathGeometry();
            using (var sink = geometry.Open())
            {
                sink.BeginFigure(points[0], FigureBegin.Hollow);
                for (int i = 1; i < points.Count; i++) sink.AddLine(points[i]);
                sink.EndFigure(FigureEnd.Open); sink.Close();
            }
            pathGeometries.Add(points, geometry); pathGeometryOrder.Enqueue(points);
        }
        roundPathStroke ??= factory!.CreateStrokeStyle(new StrokeStyleProperties
        { StartCap = CapStyle.Round, EndCap = CapStyle.Round, LineJoin = LineJoin.Round });
        return geometry;
    }
    public void SliderBody(IReadOnlyList<Vector2> points, float x, float y, float scale,
        float diameter, uint border, uint accent, float opacity)
    {
        if (points.Count < 2 || diameter <= 0 || scale <= 0 || opacity <= 0) return;
        if (TryDrawSliderRaster(points, x, y, scale, diameter, border, accent, opacity)) return;
        var geometry = PolylineGeometry(points);
        var key = (points, diameter);
        if (!sliderBorders.TryGetValue(key, out var cached))
        {
            if (sliderBorders.Count >= 128)
            {
                var oldest = sliderBorderOrder.Dequeue(); sliderBorders[oldest].Mask.Dispose(); sliderBorders.Remove(oldest);
            }
            using var recording = drawingDevice!.CreateDeviceContext(DeviceContextOptions.None);
            var mask = recording.CreateCommandList();
            recording.Target = mask;
            using (var brush = recording.CreateSolidColorBrush(new Color4(1, 1, 1, 1)))
            {
                recording.BeginDraw();
                recording.DrawGeometry(geometry, brush, diameter * .8125f, roundPathStroke);
                recording.EndDraw().CheckError();
            }
            recording.Target = null;
            mask.Close().CheckError();
            float minX = points[0].X, maxX = minX, minY = points[0].Y, maxY = minY;
            for (int i = 1; i < points.Count; i++) { minX = Math.Min(minX, points[i].X); maxX = Math.Max(maxX, points[i].X); minY = Math.Min(minY, points[i].Y); maxY = Math.Max(maxY, points[i].Y); }
            cached = (mask, new DRect(minX - diameter, minY - diameter, maxX - minX + diameter * 2, maxY - minY + diameter * 2));
            sliderBorders.Add(key, cached); sliderBorderOrder.Enqueue(key);
        }
        var previous = context!.Transform;
        try
        {
            context.Transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(x, y) * previous;
            // Raster subtraction keeps self-intersecting paths bounded by the visible layer.
            context.PushLayer(new LayerParameters1 { ContentBounds = cached.Bounds, MaskTransform = Matrix3x2.Identity,
                MaskAntialiasMode = AntialiasMode.PerPrimitive, Opacity = opacity, LayerOptions = LayerOptions1.None }, null!);
            try
            {
                context.DrawGeometry(geometry, Brush(border), diameter * .921875f, roundPathStroke);
                context.DrawImage(cached.Mask, null, null, Vortice.Direct2D1.InterpolationMode.Linear, CompositeMode.DestinationOut);
            }
            finally { context.PopLayer(); }
            context.PushLayer(new LayerParameters1 { ContentBounds = cached.Bounds, MaskTransform = Matrix3x2.Identity,
                MaskAntialiasMode = AntialiasMode.PerPrimitive, Opacity = opacity * .7f, LayerOptions = LayerOptions1.None }, null!);
            try
            {
                for (int i = 0; i < SliderTrackGradient.Steps; i++)
                    context.DrawGeometry(geometry, Brush(SliderTrackGradient.Colour(accent, i)),
                        diameter * .8125f * (1 - i / (float)SliderTrackGradient.Steps), roundPathStroke);
            }
            finally { context.PopLayer(); }
        }
        finally { context.Transform = previous; }
    }
    public void Circle(float x, float y, float radius, uint color, bool filled = true, float width = 1, float opacity = 1)
    {
        var ellipse = new Ellipse(new Vector2(x, y), radius, radius);
        if (filled) context!.FillEllipse(ellipse, Brush(color, opacity));
        else context!.DrawEllipse(ellipse, Brush(color, opacity), width);
    }
    public float MeasureText(string text, float size, bool bold = false)
    {
        var layout = TextLayout(text, size, 10000, size * 2, bold);
        return layout.Metrics.WidthIncludingTrailingWhitespace;
    }
    public void Text(string text, float x, float y, float size, uint color, float maxWidth = 10000, bool bold = false)
        => TextOpacity(text, x, y, size, color, maxWidth, bold, 1);
    public float MeasureStyledText(string text, float size, bool bold, bool italic)
        => TextLayout(text, size, 10000, size * 2, bold, italic).Metrics.WidthIncludingTrailingWhitespace;
    public void StyledText(string text, float x, float y, float size, uint color, float maxWidth, bool bold, bool italic)
    {
        if (maxWidth <= 0 || string.IsNullOrEmpty(text)) return;
        context!.DrawTextLayout(new Vector2(x, y), TextLayout(text, size, maxWidth, size * 1.8f, bold, italic), Brush(color), DrawTextOptions.Clip);
    }
    public void TextOpacity(string text, float x, float y, float size, uint color, float maxWidth, bool bold, float opacity)
    {
        if (maxWidth <= 0 || string.IsNullOrEmpty(text)) return;
        var layout = TextLayout(text, size, maxWidth, size * 1.8f, bold);
        context!.DrawTextLayout(new Vector2(x, y), layout, Brush(color, opacity), DrawTextOptions.Clip);
    }
    private IDWriteTextLayout TextLayout(string text, float size, float width, float height, bool bold, bool italic = false)
    {
        var key = new TextLayoutKey(text, size, width, height, bold, italic);
        if (!textLayouts.TryGetValue(key, out var cached))
        {
            // Dense stacks reuse labels such as NC; position and colour do not affect shaping.
            if (textLayouts.Count >= TextLayoutLimit)
            {
                KeyValuePair<TextLayoutKey, CachedTextLayout> oldest = default;
                foreach (var entry in textLayouts)
                    if (oldest.Value is null || entry.Value.Used < oldest.Value.Used) oldest = entry;
                textLayouts.Remove(oldest.Key);
                oldest.Value.Layout.Dispose();
            }
            cached = new(textFactory!.CreateTextLayout(text, TextFormat(size, bold, italic), width, height));
            textLayouts.Add(key, cached);
            TextLayoutBuildCount++;
        }
        cached.Used = ++textLayoutClock;
        return cached.Layout;
    }
    private IDWriteTextFormat TextFormat(float size, bool bold, bool italic)
    {
        if (!formats.TryGetValue((size, bold, italic), out var format))
        {
            // Animated combo sizes and continuous zoom must not retain a native format for every frame.
            if (formats.Count >= TextFormatLimit)
            {
                var oldest = formatOrder.Dequeue();
                formats[oldest].Dispose(); formats.Remove(oldest);
            }
            format = textFactory!.CreateTextFormat("Segoe UI", null, bold ? FontWeight.SemiBold : FontWeight.Normal,
                italic ? FontStyle.Italic : FontStyle.Normal, FontStretch.Normal, size, "zh-CN");
            format.WordWrapping = WordWrapping.NoWrap;
            formats.Add((size, bold, italic), format);
            formatOrder.Enqueue((size, bold, italic));
        }
        return format;
    }
    public void Clip(Rect r) { context!.PushAxisAlignedClip(Convert(r), AntialiasMode.PerPrimitive); clipDepth++; }
    public void Unclip() { if (clipDepth > 0) { context!.PopAxisAlignedClip(); clipDepth--; } }

    public bool Image(string filePath, Rect destination, uint tint = 0xFFFFFF, Rect? source = null, float opacity = 1)
        => DrawImage(filePath, destination, tint, source, opacity, false);

    public bool BackgroundImage(string filePath, Rect destination)
        => DrawImage(filePath, destination, 0xFFFFFF, null, 1, true);

    public void DimBackground(Rect bounds, uint color, float opacity)
    {
        var previous = context!.AntialiasMode;
        try
        {
            // Cover every device pixel touched by the bitmap's fractional destination edges.
            float scale = dpi / 96;
            float left = MathF.Floor(bounds.X * scale) / scale, top = MathF.Floor(bounds.Y * scale) / scale;
            float right = MathF.Ceiling(bounds.Right * scale) / scale, bottom = MathF.Ceiling(bounds.Bottom * scale) / scale;
            context.AntialiasMode = AntialiasMode.Aliased;
            Fill(new(left, top, right - left, bottom - top), color, opacity: opacity);
        }
        finally { context.AntialiasMode = previous; }
    }

    private bool DrawImage(string filePath, Rect destination, uint tint, Rect? source, float opacity, bool fill)
    {
        if (!ValidRectangle(destination)) return false;
        ImageKey key = default;
        try
        {
            if (!imageVersions.TryGetValue(filePath, out var version))
            {
                var file = new FileInfo(filePath);
                version = file.Exists ? (file.LastWriteTimeUtc.Ticks, file.Length) : (0, 0);
                imageVersions[filePath] = version;
            }
            if (version.Length is < 24 or > 32 * 1024 * 1024) return false;
            key = new(filePath, tint & 0xFFFFFF, version.Version, version.Length);
            if (failedImages.Contains(key)) return false;
            CachedImage image;
            if (fill)
            {
                // A full-size background must not evict the skin on every frame.
                if (beatmapBackground is not { } background || background.Key.Version != key.Version || background.Key.Length != key.Length
                    || background.Key.Tint != key.Tint || !string.Equals(background.Key.Path, key.Path, StringComparison.OrdinalIgnoreCase))
                {
                    var decoded = LoadImage(filePath, key.Tint);
                    beatmapBackground?.Image.Bitmap.Dispose();
                    beatmapBackground = (key, decoded);
                    beatmapBackgroundVersion = FruitsAtelier.App.Media.MediaFileVersion.Read(filePath);
                    ImageDecodeCount++;
                }
                image = beatmapBackground.Value.Image;
            }
            else if (string.Equals(filePath, bookmarkToolbarPath, StringComparison.OrdinalIgnoreCase))
            {
                // This hover-only chrome stays resident without evicting the visible scene.
                if (bookmarkToolbar is not { } toolbar || toolbar.Key != key)
                {
                    var decoded = LoadImage(filePath, key.Tint);
                    bookmarkToolbar?.Image.Bitmap.Dispose();
                    bookmarkToolbar = (key, decoded);
                    ImageDecodeCount++;
                }
                image = bookmarkToolbar.Value.Image;
            }
            else if (!images.TryGetValue(key, out image!))
            {
                image = LoadImage(filePath, key.Tint);
                ImageDecodeCount++;
                long bytes = (long)image.Width * image.Height * 4;
                while (images.Count > 0 && (imageBytes + bytes > imageCacheLimit || images.Count >= 128))
                {
                    var oldest = images.MinBy(entry => entry.Value.Used);
                    images.Remove(oldest.Key);
                    imageBytes -= (long)oldest.Value.Width * oldest.Value.Height * 4;
                    oldest.Value.Bitmap.Dispose();
                }
                images.Add(key, image);
                imageBytes += bytes;
            }
            image.Used = ++imageClock;
            var region = source ?? new Rect(0, 0, image.Width, image.Height);
            if (fill)
            {
                float scale = Math.Max(destination.Width / image.Width, destination.Height / image.Height);
                // Division can round a full-image crop past the source edge.
                float w = Math.Min(image.Width, destination.Width / scale), h = Math.Min(image.Height, destination.Height / scale);
                region = new((image.Width - w) / 2, (image.Height - h) / 2, w, h);
            }
            if (!ValidRectangle(region) || region.X < 0 || region.Y < 0 || region.Right > image.Width || region.Bottom > image.Height) return false;
            context!.DrawBitmap(image.Bitmap, Convert(destination), opacity, Vortice.Direct2D1.BitmapInterpolationMode.Linear, Convert(region));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
            or OverflowException or SharpGen.Runtime.SharpGenException)
        {
            if (failedImages.Count >= 256) failedImages.Clear();
            if (failedImages.Add(key)) AppLog.Write($"Skin image unavailable: {filePath}: {ex.Message}");
            return false;
        }
    }

    public bool CatcherImage(string filePath, Rect destination, uint tint, float opacity, bool additive, bool flipHorizontal)
    {
        var previous = context!.Transform;
        try
        {
            if (flipHorizontal) context.Transform = System.Numerics.Matrix3x2.CreateScale(-1, 1,
                new System.Numerics.Vector2(destination.X + destination.Width / 2, 0)) * previous;
            return additive ? AdditiveImage(filePath, destination, tint, opacity) : Image(filePath, destination, tint, opacity: opacity);
        }
        finally { context.Transform = previous; }
    }

    public bool SpriteImage(string filePath, Rect destination, uint tint, Rect source, float opacity, float rotation, bool additive)
    {
        var transform = context!.Transform;
        var blend = context.PrimitiveBlend;
        try
        {
            context.Transform = Matrix3x2.CreateRotation(rotation * MathF.PI / 180,
                new Vector2(destination.X + destination.Width / 2, destination.Y + destination.Height / 2)) * transform;
            if (additive) context.PrimitiveBlend = PrimitiveBlend.Add;
            return Image(filePath, destination, tint, source, opacity);
        }
        finally { context.Transform = transform; context.PrimitiveBlend = blend; }
    }

    public bool AdditiveImage(string filePath, Rect destination, uint tint, float opacity)
    {
        var previous = context!.PrimitiveBlend;
        try { context.PrimitiveBlend = PrimitiveBlend.Add; return Image(filePath, destination, tint, opacity: opacity); }
        finally { context.PrimitiveBlend = previous; }
    }

    public void MaskPreview(byte[] pixels, int width, int height, Rect destination)
    {
        imagingFactory ??= new IWICImagingFactory();
        using var source = imagingFactory.CreateBitmapFromMemory((uint)width, (uint)height,
            Vortice.WIC.PixelFormat.Format32bppPBGRA, pixels, (uint)width * 4);
        var properties = new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, BitmapOptions.None);
        using var bitmap = context!.CreateBitmapFromWicBitmap(source, properties);
        context.DrawBitmap(bitmap, Convert(destination), 1, Vortice.Direct2D1.BitmapInterpolationMode.NearestNeighbor, new DRect(0, 0, width, height));
    }

    public bool Thumbnail(string filePath, Rect destination)
    {
        if (!ValidRectangle(destination) || thumbnails.Get(filePath) is not { } pixels) return false;
        if (!thumbnailImages.TryGetValue(filePath, out var cached) || !ReferenceEquals(cached.Pixels, pixels))
        {
            if (cached.Bitmap is not null) { cached.Bitmap.Dispose(); thumbnailImages.Remove(filePath); }
            if (thumbnailImages.Count >= 128)
            {
                var oldest = thumbnailImages.MinBy(pair => pair.Value.Used);
                oldest.Value.Bitmap.Dispose(); thumbnailImages.Remove(oldest.Key);
            }
            imagingFactory ??= new IWICImagingFactory();
            using var source = imagingFactory.CreateBitmapFromMemory(pixels.Width, pixels.Height, Vortice.WIC.PixelFormat.Format32bppPBGRA, pixels.Pixels, pixels.Width * 4);
            var properties = new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, BitmapOptions.None);
            cached = (pixels, context!.CreateBitmapFromWicBitmap(source, properties), 0);
        }
        thumbnailImages[filePath] = (pixels, cached.Bitmap, ++thumbnailClock);
        float scale = Math.Min(destination.Width / pixels.Width, destination.Height / pixels.Height);
        var fitted = new Rect(destination.X + (destination.Width - pixels.Width * scale) / 2, destination.Y + (destination.Height - pixels.Height * scale) / 2, pixels.Width * scale, pixels.Height * scale);
        context!.DrawBitmap(cached.Bitmap, Convert(fitted), 1, Vortice.Direct2D1.BitmapInterpolationMode.Linear, new DRect(0, 0, pixels.Width, pixels.Height));
        return true;
    }
    private static readonly FruitsAtelier.Core.LibraryFileCache thumbnailCache = new("thumbnails-windows", "pbgra-192x152-1");
    private static ThumbnailPixels? LoadThumbnail(string path)
    {
        var fingerprint = thumbnailCache.Fingerprint(path);
        if (thumbnailCache.Read(path) is { Length: >= 12 } data)
        {
            uint w = BitConverter.ToUInt32(data, 0), h = BitConverter.ToUInt32(data, 4);
            if (w is > 0 and <= 192 && h is > 0 and <= 152 && data.Length == 8 + w * h * 4)
                return new(w, h, data[8..]);
        }
        var pixels = DecodeThumbnail(path);
        if (pixels is null) return null;
        var bytes = new byte[8 + pixels.Pixels.Length];
        BitConverter.GetBytes(pixels.Width).CopyTo(bytes, 0);
        BitConverter.GetBytes(pixels.Height).CopyTo(bytes, 4);
        pixels.Pixels.CopyTo(bytes, 8);
        thumbnailCache.Write(path, fingerprint, bytes);
        return pixels;
    }
    private static ThumbnailPixels? DecodeThumbnail(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length is < 24 or > 32 * 1024 * 1024) return null;
        using var factory = new IWICImagingFactory();
        using var decoder = factory.CreateDecoderFromFileName(path, FileAccess.Read, DecodeOptions.CacheOnLoad);
        using var frame = decoder.GetFrame(0);
        frame.GetSize(out uint width, out uint height);
        if (width is < 1 or > 16384 || height is < 1 or > 16384 || (long)width * height > 32 * 1024 * 1024) return null;
        double scale = Math.Min(1, Math.Min(192d / width, 152d / height));
        width = Math.Max(1, (uint)(width * scale)); height = Math.Max(1, (uint)(height * scale));
        using var scaler = factory.CreateBitmapScaler();
        scaler.Initialize(frame, width, height, Vortice.WIC.BitmapInterpolationMode.Fant);
        using var converter = factory.CreateFormatConverter();
        converter.Initialize(scaler, Vortice.WIC.PixelFormat.Format32bppPBGRA).CheckError();
        var pixels = new byte[width * height * 4];
        converter.CopyPixels(width * 4, pixels);
        return new(width, height, pixels);
    }
    private CachedImage LoadImage(string path, uint tint)
    {
        imagingFactory ??= new IWICImagingFactory();
        using var decoder = imagingFactory.CreateDecoderFromFileName(path, FileAccess.Read, DecodeOptions.CacheOnLoad);
        using var frame = decoder.GetFrame(0);
        frame.GetSize(out uint imageWidth, out uint imageHeight);
        if (imageWidth is < 1 or > 4096 || imageHeight is < 1 or > 4096) throw new ArgumentException("PNG dimensions exceed the supported 4096 pixel limit.");
        using var converter = imagingFactory.CreateFormatConverter();
        converter.Initialize(frame, Vortice.WIC.PixelFormat.Format32bppPBGRA).CheckError();
        var properties = new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, BitmapOptions.None);
        if (tint == 0xFFFFFF)
            return new(context!.CreateBitmapFromWicBitmap(converter, properties), (int)imageWidth, (int)imageHeight);

        uint stride = checked(imageWidth * 4);
        var pixels = new byte[checked((int)(stride * imageHeight))];
        converter.CopyPixels(stride, pixels);
        uint red = (tint >> 16) & 255, green = (tint >> 8) & 255, blue = tint & 255;
        // Multiply premultiplied colour channels without changing alpha, so tinted edges remain transparent.
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = (byte)((pixels[i] * blue + 127) / 255);
            pixels[i + 1] = (byte)((pixels[i + 1] * green + 127) / 255);
            pixels[i + 2] = (byte)((pixels[i + 2] * red + 127) / 255);
        }
        using var tinted = imagingFactory.CreateBitmapFromMemory(imageWidth, imageHeight, Vortice.WIC.PixelFormat.Format32bppPBGRA, pixels, stride);
        return new(context!.CreateBitmapFromWicBitmap(tinted, properties), (int)imageWidth, (int)imageHeight);
    }

    private static bool ValidRectangle(Rect rect) => float.IsFinite(rect.X) && float.IsFinite(rect.Y)
        && float.IsFinite(rect.Width) && float.IsFinite(rect.Height) && rect.Width > 0 && rect.Height > 0;

    private void ClearImages()
    {
        beatmapBackground?.Image.Bitmap.Dispose(); beatmapBackground = null;
        bookmarkToolbar?.Image.Bitmap.Dispose();
        bookmarkToolbar = null;
        foreach (var image in images.Values) image.Bitmap.Dispose();
        images.Clear();
        imageBytes = 0;
    }

    public void ReleaseDifficultyResources()
    {
        ReleaseMedia();
        ReleaseDifficultyGeometry();
        beatmapBackground?.Image.Bitmap.Dispose(); beatmapBackground = null;
    }

    public void ReleaseDifficultyResources(bool preserveMedia)
    {
        if (!preserveMedia) { ReleaseDifficultyResources(); return; }
        ReleaseDifficultyGeometry();
        ReuseMediaResources();
    }

    private void ReleaseDifficultyGeometry()
    {
        ClearPatternRasters();
        foreach (var layout in textLayouts.Values) layout.Layout.Dispose();
        textLayouts.Clear();
        ClearSliderRasters();
        foreach (var geometry in pathGeometries.Values) geometry.Dispose();
        pathGeometries.Clear(); pathGeometryOrder.Clear();
        foreach (var border in sliderBorders.Values) border.Mask.Dispose();
        sliderBorders.Clear(); sliderBorderOrder.Clear();
    }

    public void Dispose()
    {
        ReleaseDifficultyResources();
        thumbnails.Dispose();
        foreach (var thumbnail in thumbnailImages.Values) thumbnail.Bitmap.Dispose();
        thumbnailImages.Clear();
        ClearImages();
        imagingFactory?.Dispose(); imagingFactory = null;
        foreach (var format in formats.Values) format.Dispose(); formats.Clear();
        formatOrder.Clear();
        ClearLineGradients();
        flashlightBrush?.Dispose(); flashlightBrush = null;
        solidBrush?.Dispose(); solidBrush = null;
        roundPathStroke?.Dispose(); roundPathStroke = null;
        if (context is not null) context.Target = null;
        target?.Dispose(); target = null;
        recordingStaging?.Dispose(); recordingTexture?.Dispose();
        context?.Dispose(); context = null;
        drawingDevice?.Dispose(); drawingDevice = null;
        factory?.Dispose(); factory = null;
        textFactory?.Dispose(); textFactory = null;
        frameReady?.Dispose(); frameReady = null;
        swapChain?.Dispose(); swapChain = null;
        immediateContext?.Dispose(); immediateContext = null;
        device?.Dispose(); device = null;
        displayDiagnostics?.Dispose();
    }
}
