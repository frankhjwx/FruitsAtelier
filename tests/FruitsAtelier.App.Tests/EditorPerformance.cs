using System.Diagnostics;
using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

internal static class EditorPerformance
{
    public static int RunTestplayEditing(string path)
    {
        var document = Path.GetExtension(path).Equals(".osu", StringComparison.OrdinalIgnoreCase)
            ? OsuBeatmapReader.ReadFile(path) : ProjectSerializer.ReadFile(path);
        document.AudioPath = null;
        var clock = new BenchmarkClock();
        var view = new EditorView(false, clock); view.LoadDocument(document);
        view.LibrarySettings.TestplayStartupDelaySeconds = 0;
        var canvas = new CountCanvas(); view.Render(canvas, 1440, 900);
        var history = (EditorHistory)typeof(EditorView).GetProperty("history",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;
        Measure("Fresh");
        for (int i = 0; i < 600; i++)
        {
            history.Begin("Move fruit");
            view.Document.Fruits[0].X = document.Fruits[0].X + (i % 2 == 0 ? 1 : 0);
            history.Commit(); view.Render(canvas, 1440, 900);
            if ((i + 1) % 100 == 0) Console.WriteLine($"Committed {i + 1}/600 edits");
        }
        if (!view.Document.ContentEquals(document)) throw new Exception("Editing benchmark changed final content.");
        Measure("After 600 edits");
        view.NewProject();
        return 0;

        void Measure(string label)
        {
            view.StartTestplay();
            if (!view.IsTestplaying) throw new Exception("Testplay benchmark did not start.");
            view.KeyDown(9, false, false); view.KeyUp(9);
            var frames = new List<double>();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            int gen2 = GC.CollectionCount(2);
            for (int i = 0; i < 2400; i++)
            {
                clock.Advance(1000d / 120);
                var watch = Stopwatch.StartNew(); view.Render(canvas, 1440, 900);
                if (!view.IsTestplaying) throw new Exception("Map ended before the testplay sample completed.");
                if (i >= 120) frames.Add(watch.Elapsed.TotalMilliseconds);
            }
            long allocation = GC.GetAllocatedBytesForCurrentThread() - bytes;
            frames.Sort();
            Console.WriteLine($"{label} testplay CPU: median={frames[frames.Count / 2]:F3} ms, p95={frames[(int)(frames.Count * .95)]:F3} ms, max={frames[^1]:F3} ms; allocated={allocation / 2400} B/frame, heap={GC.GetTotalMemory(false) / 1024 / 1024} MiB, Gen2={GC.CollectionCount(2) - gen2}");
            view.StopTestplay();
        }
    }

    private sealed class BenchmarkClock : TimeProvider
    {
        private double milliseconds;
        public override long TimestampFrequency => 1_000_000;
        public override long GetTimestamp() => (long)(milliseconds * 1000);
        public void Advance(double value) => milliseconds += value;
    }

    public static int RunFruitPlacement(string path, bool movement = false)
    {
        var document = Path.GetExtension(path).Equals(".osu", StringComparison.OrdinalIgnoreCase)
            ? OsuBeatmapReader.ReadFile(path) : ProjectSerializer.ReadFile(path);
        var ui = new Ui(); ui.LoadDocument(document); ui.Key('F');
        if (movement) ui.ClickText(FruitsAtelier.Localization.Strings.Get("movement.analysis"));
        Console.WriteLine($"Fruit placement: fruits={document.Fruits.Count}, sliders={document.ImportedSliders.Count}, bananas={document.BananaShowers.Count}");
        var conversionCache = new CatchConversionCache();
        var writeCache = new OsuWriteCache();
        foreach (bool export in new[] { false, true })
        {
            for (int i = 0; i < 4; i++)
            {
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                var timer = Stopwatch.StartNew();
                if (export)
                {
                    var result = OsuBeatmapWriter.Serialize(document, cache: writeCache);
                    if (i == 3) Console.WriteLine($"Export sequence matches={result.ObjectSequenceMatches}; objects={result.PlayableObjects.Count}; text={result.Text.Length}; diagnostics={string.Join("; ", result.Diagnostics.TakeLast(3))}");
                }
                else _ = CatchStreamConverter.Convert(document, cache: conversionCache);
                if (i == 3) Console.WriteLine($"Warm {(export ? "export" : "conversion")}: {timer.Elapsed.TotalMilliseconds:F2} ms, {(GC.GetAllocatedBytesForCurrentThread() - bytes) / 1024} KiB");
            }
        }
        foreach (bool click in new[] { false, true })
        {
            var samples = new List<double>();
            var dispatch = new List<double>();
            var render = new List<double>();
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 24; i++)
            {
                var watch = Stopwatch.StartNew();
                if (click)
                {
                    var p = ui.ScreenAt(1250, 50 + i * 16);
                    ui.View.PointerDown(p.X, p.Y, 0, false, false);
                    double inputMs = watch.Elapsed.TotalMilliseconds;
                    ui.Paint(); ui.View.PointerUp(p.X, p.Y, 0); ui.Paint();
                    if (i >= 4) { dispatch.Add(inputMs); render.Add(watch.Elapsed.TotalMilliseconds - inputMs); }
                }
                else ui.MoveMap(1250, 50 + i * 16);
                if (i >= 4) samples.Add(watch.Elapsed.TotalMilliseconds);
            }
            samples.Sort();
            Console.WriteLine($"{(click ? "Click + render" : "Hover + render")}: median={samples[10]:F2} ms, p95={samples[19]:F2} ms, allocation={(GC.GetAllocatedBytesForCurrentThread() - allocated) / 24 / 1024} KiB/operation");
            if (click) { dispatch.Sort(); render.Sort(); Console.WriteLine($"  Dispatch median={dispatch[10]:F2} ms; rendering median={render[10]:F2} ms"); }
        }
        ui.View.NewProject();
        foreach (var (name, key, draft) in new[] { ("Fruit", (int)'F', false), ("FSlider", (int)'B', false), ("FSlider draft", (int)'B', true) })
        foreach (bool grid in new[] { false, true })
        {
            var playback = new Ui(); playback.LoadDocument(document); playback.Key(key);
            if (movement) playback.ClickText(FruitsAtelier.Localization.Strings.Get("movement.analysis"));
            playback.View.UpdateTransport(30000, document.DurationMs, true, true, false, null, document.AudioPath);
            playback.Paint();
            var plot = playback.View.CanvasPlotBounds;
            playback.View.PointerMove(plot.X + plot.Width / 2, plot.Y + plot.Height / 2, false, false);
            if (draft)
            {
                int tracks = playback.View.Document.Tracks.Count;
                playback.View.PointerDown(plot.X + plot.Width / 2, plot.Y + plot.Height / 2, 0, false, false);
                playback.View.PointerUp(plot.X + plot.Width / 2, plot.Y + plot.Height / 2, 0);
                if (playback.View.Document.Tracks.Count != tracks + 1) throw new Exception("Slider draft did not start.");
            }
            playback.View.SetModifiers(false, grid);
            var frames = new List<double>();
            long bytes = 0;
            for (int i = 0; i < 140; i++)
            {
                if (i == 20) bytes = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                playback.View.UpdateTransport(30000 + i * 1000d / 120, document.DurationMs, true, true, false, null, document.AudioPath);
                playback.Paint();
                if (i >= 20) frames.Add(watch.Elapsed.TotalMilliseconds);
            }
            long allocation = GC.GetAllocatedBytesForCurrentThread() - bytes;
            if (!playback.View.AudioPlaying || playback.View.PlayheadMs < 30000) throw new Exception("Playback benchmark did not advance.");
            frames.Sort();
            Console.WriteLine($"{name} hover playback (grid={grid}): median={frames[60]:F2} ms, p95={frames[114]:F2} ms, allocation={allocation / 120 / 1024} KiB/frame");
            playback.View.NewProject();
        }
        return 0;
    }

    public static int RunAnchorDrag(string path)
    {
        var document = ProjectSerializer.ReadFile(path);
        if (document.Tracks.Count == 0) ImportedSliderEditing.ConvertAll(document, derandomizeDroplets: false);
        var view = new EditorView(false); view.LoadDocument(document);
        var canvas = new CountCanvas(); view.Render(canvas, 1440, 900);
        var track = view.Document.Tracks.First(t => t.Nodes.Count > 2 && t.SpanCount == 1);
        var node = track.Nodes[1];
        var before = view.Document.DeepClone();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var kind = typeof(EditorView).GetNestedType("DragKind", System.Reflection.BindingFlags.NonPublic)!;
        typeof(EditorView).GetMethod("BeginNodeDrag", flags)!.Invoke(view,
            [track, node, Enum.Parse(kind, "Anchor"), 500f, 500f]);
        var samples = new List<double>();
        for (int i = 0; i < 24; i++)
        {
            var watch = Stopwatch.StartNew();
            view.PointerMove(500f + (i % 2 == 0 ? 6 : -6), 500f, false, false);
            view.Render(canvas, 1440, 900);
            if (i >= 4) samples.Add(watch.Elapsed.TotalMilliseconds);
        }
        if (view.Document.ContentEquals(before)) throw new Exception("Benchmark did not move the anchor.");
        samples.Sort();
        Console.WriteLine($"Anchor drag CPU: tracks={document.Tracks.Count}, nodes={document.Tracks.Sum(t => t.Nodes.Count)}, median={samples[10]:F2} ms, p95={samples[18]:F2} ms");
        view.CancelInteraction(); view.Render(canvas, 1440, 900);
        if (!view.Document.ContentEquals(before)) throw new Exception("Cancelled anchor drag changed content.");
        view.NewProject();
        return 0;
    }

    public static int RunSliderDraft(string path)
    {
        var document = ProjectSerializer.ReadFile(path);
        document.AudioPath = null; document.SourcePath = null;
        Console.WriteLine($"Slider draft: tracks={document.Tracks.Count}, fruits={document.Fruits.Count}, timing={document.TimingPoints.Count}");
        var baseline = CatchStreamConverter.Convert(document);
        Console.WriteLine($"Parents with tiny droplets={baseline.Objects.Where(o => o.Kind == CatchObjectKind.TinyDroplet).Select(o => o.SourceId).Distinct().Count()}; curve controls={document.Tracks.Sum(t => t.Nodes.Count(n => n.OutgoingCurve is not null))}");
        foreach (var mode in new SliderEditingMode?[] { SliderEditingMode.OsuLegacy, SliderEditingMode.PenTool, null })
        foreach (bool varyTime in new[] { false, true })
        {
            bool freehand = mode is null;
            if (freehand && !varyTime) continue;
            var ui = new Ui(); ui.LoadDocument(document);
            if (mode is { } editingMode) ui.View.SetSliderEditingMode(editingMode);
            else
            {
                ui.View.SetFreehandPlacement();
                ui.View.SetDrawingOptions(new() { FlowSnap = true });
            }
            ui.Key('B');
            if (freehand) ui.DownMap(1000, 25); else ui.ClickMap(1000, 25);
            if (ui.View.Document.Tracks.Count != document.Tracks.Count + 1) throw new Exception("Slider draft did not start.");
            var dispatch = new List<double>(); var render = new List<double>(); var allocated = new List<long>();
            ui.View.Performance.Enabled = true;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var exportField = typeof(EditorView).GetField("playableExport", flags)!;
            var beforeExport = exportField.GetValue(ui.View);
            for (int i = 0; i < 64; i++)
            {
                var point = freehand ? ui.ScreenAt(1020 + i * 20, 25 + 4 * i + 45 * Math.Sin(i * .1))
                    : ui.ScreenAt(1500 + (varyTime ? i % 8 * 125 : 0), 100 + i % 12 * 20);
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                var timer = Stopwatch.StartNew(); ui.View.PointerMove(point.X, point.Y, false, false);
                double input = timer.Elapsed.TotalMilliseconds;
                timer.Restart(); ui.Paint(); double paint = timer.Elapsed.TotalMilliseconds;
                if (i >= 4) { dispatch.Add(input); render.Add(paint); allocated.Add(GC.GetAllocatedBytesForCurrentThread() - bytes); }
                if (!ReferenceEquals(beforeExport, exportField.GetValue(ui.View)))
                    throw new Exception("Draft pointer movement replaced the committed export.");
            }
            dispatch.Sort(); render.Sort(); allocated.Sort();
            Console.WriteLine($"{mode?.ToString() ?? "Freehand"}, {(varyTime ? "time and X" : "X only")}: dispatch median={dispatch[30]:F2} ms, p95={dispatch[57]:F2} ms; render median={render[30]:F2} ms, p95={render[57]:F2} ms; allocated={allocated[30] / 1024} KiB/frame");
            Console.WriteLine(ui.View.Performance.Drain());
            ui.View.CancelInteraction(); ui.Paint();
            if (!ui.View.Document.ContentEquals(document)) throw new Exception("Cancelled draft changed content.");
            ui.Key('B');
            if (freehand) { ui.DownMap(1000, 25); ui.MoveMap(1500, 220); }
            else { ui.ClickMap(1000, 25); ui.ClickMap(2375, 320, ctrl: true); }
            var tail = ui.ScreenAt(2375, 320);
            var finish = Stopwatch.StartNew();
            if (freehand) ui.View.PointerUp(tail.X, tail.Y, 0); else ui.View.KeyDown(13, false, false);
            double finishMs = finish.Elapsed.TotalMilliseconds;
            finish.Restart(); ui.Paint();
            double firstPaintMs = finish.Elapsed.TotalMilliseconds;
            var pendingFrames = new List<double>();
            while (ui.View.ConversionRefreshing && finish.Elapsed.TotalSeconds < 30)
            {
                var frame = Stopwatch.StartNew(); ui.Paint(); pendingFrames.Add(frame.Elapsed.TotalMilliseconds);
                Thread.Sleep(1);
            }
            if (ui.View.ConversionRefreshing) throw new Exception("Background conversion timed out.");
            double completionMs = finish.Elapsed.TotalMilliseconds;
            DraftConversionTests.AssertExport(ui.View);
            Console.WriteLine($"Completion: dispatch={finishMs:F2} ms; first render={firstPaintMs:F2} ms; background wall={completionMs:F2} ms; pending render max={pendingFrames.DefaultIfEmpty().Max():F2} ms; completed export/NM/HR match uncached oracle");
            ui.View.NewProject();
        }
        return 0;
    }

    public static int RunSliderDrag(string path)
    {
        var document = OsuBeatmapReader.ReadFile(path);
        Console.WriteLine($"Slider drag CPU benchmark: sliders={document.ImportedSliders.Count}, fruits={document.Fruits.Count}");
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var begin = typeof(EditorView).GetMethod("BeginSliderObjectDrag", flags)!;
        var move = typeof(EditorView).GetMethod("MoveSliderObject", flags)!;
        foreach (bool tail in new[] { false, true })
        {
            var view = new EditorView(false); view.LoadDocument(document);
            var canvas = new CountCanvas(); view.Render(canvas, 1440, 900);
            var source = document.ImportedSliders.First(s => s.TimeMs >= 30000 && s.SpanCount == 1);
            var edges = view.Conversion.Objects.Where(o => o.SourceId == source.Id && o.Kind == CatchObjectKind.Fruit).ToArray();
            var target = tail ? edges[^1] : edges[0];
            Console.WriteLine($"{(tail ? "Tail" : "Head")} at {target.TimeMs:F2} ms, x={target.X:F2}");
            begin.Invoke(view, [target, 500f, 500f]);
            for (int i = 0; i < 8; i++)
            {
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                move.Invoke(view, [500f + (i % 2 == 0 ? 6 : -6)]);
                double moveMs = watch.Elapsed.TotalMilliseconds;
                watch.Restart(); view.Render(canvas, 1440, 900);
                Console.WriteLine($"  move={moveMs:F2} ms, render={watch.Elapsed.TotalMilliseconds:F2} ms, allocated={(GC.GetAllocatedBytesForCurrentThread() - bytes) / 1024} KiB");
            }
            view.CancelInteraction(); view.NewProject();
        }
        return 0;
    }

    public static int RunMap(string path, bool lazer = false, double startMs = 89038)
    {
        long initialAllocation = GC.GetTotalAllocatedBytes();
        var watch = Stopwatch.StartNew();
        var document = Path.GetExtension(path).Equals(".osu", StringComparison.OrdinalIgnoreCase)
            ? OsuBeatmapReader.ReadFile(path) : ProjectSerializer.ReadFile(path);
        Console.WriteLine($"Read: {watch.Elapsed.TotalMilliseconds:F1} ms; sliders={document.ImportedSliders.Count}; timing={document.TimingPoints.Count}");
        var view = new EditorView();
        view.LibrarySettings.LazerEditing = lazer;
        watch.Restart(); view.LoadDocument(document);
        Console.WriteLine($"LoadDocument: {watch.Elapsed.TotalMilliseconds:F1} ms");
        watch.Restart(); _ = view.Conversion;
        Console.WriteLine($"Conversion: {watch.Elapsed.TotalMilliseconds:F1} ms");
        ReportMemory("Loaded");
        var canvas = new CountCanvas();
        view.Render(canvas, 1440, 900);
        view.Wheel(view.CanvasPlotBounds.X, view.CanvasPlotBounds.Bottom,
            (float)(120 * Math.Log(.32 / view.CanvasZoom) / Math.Log(1.16)), true, true);
        var snap = view.SnapSliderBounds;
        view.PointerDown(snap.Right - 31, snap.Y + snap.Height / 2, 0, false, false);
        view.PointerUp(snap.Right - 31, snap.Y + snap.Height / 2, 0);
        view.RequestScheduleHitsound = (_, _) => { };
        view.RequestPrepareHitsound = _ => { };
        view.HitsoundLookaheadMs = 250;
        view.StartHitsounds(startMs);
        var frames = new List<double>();
        var transport = new List<double>();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 120; i++)
        {
            watch.Restart();
            view.UpdateTransport(startMs + i * 1000d / 120, document.DurationMs, true, true, false, null, document.AudioPath);
            if (i >= 20) transport.Add(watch.Elapsed.TotalMilliseconds);
            watch.Restart(); view.Render(canvas, 1440, 900);
            if (i >= 20) frames.Add(watch.Elapsed.TotalMilliseconds);
        }
        frames.Sort();
        transport.Sort();
        Console.WriteLine($"Transport + hitsound scheduling CPU: median={transport[50]:F3} p95={transport[95]:F3} ms (silent callbacks)");
        Console.WriteLine($"Playback CPU render: median={frames[50]:F3} p95={frames[95]:F3} ms; allocations={(GC.GetAllocatedBytesForCurrentThread() - allocated) / 120 / 1024} KiB/frame");
        foreach (string phase in new[] { "EnsureConversion", "DrawChrome", "DrawInspector", "DrawCanvas", "DrawCanvasCatchObjects", "DrawObjectTimeline", "DrawTransport", "DrawStatus" })
        {
            var method = typeof(EditorView).GetMethod(phase, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            Action run = phase == "EnsureConversion" ? method.CreateDelegate<Action>(view) : () => method.Invoke(view, [canvas]);
            var samples = new List<double>();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 40; i++) { watch.Restart(); run(); samples.Add(watch.Elapsed.TotalMilliseconds); }
            samples.Sort();
            Console.WriteLine($"  {phase}: median={samples[20]:F3} p95={samples[38]:F3} ms; allocated={(GC.GetAllocatedBytesForCurrentThread() - bytes) / 40 / 1024} KiB/call");
        }
        ReportMemory("Measured");
        void ReportMemory(string label)
        {
            using var process = Process.GetCurrentProcess(); process.Refresh();
            Console.WriteLine($"{label} memory: working={process.WorkingSet64 / 1048576d:F1} MiB, peak={process.PeakWorkingSet64 / 1048576d:F1} MiB, private={process.PrivateMemorySize64 / 1048576d:F1} MiB, managed={GC.GetTotalMemory(false) / 1048576d:F1} MiB; cumulative allocation={(GC.GetTotalAllocatedBytes() - initialAllocation) / 1048576d:F1} MiB");
        }
        if (lazer)
        {
            view.LibrarySettings.LazerDistanceCustomSpeeds = [.25, .75, 1.25, 1.5, 1.75, 2, 2.5, 3];
            if (!view.DistanceSnapEnabled) view.KeyDown('T', false, false);
            view.KeyDown('2', false, false);
            var plot = view.CanvasPlotBounds;
            view.PointerMove(plot.X + plot.Width / 2, plot.Y + plot.Height / 2, false, false);
            for (int i = 0; i < 20; i++) view.Render(canvas, 1440, 900);
            if (view.LazerDistanceGuideCount == 0) throw new Exception("Guide benchmark requires visible guides.");
            frames.Clear();
            allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 120; i++)
            {
                watch.Restart(); view.Render(canvas, 1440, 900); frames.Add(watch.Elapsed.TotalMilliseconds);
            }
            frames.Sort();
            Console.WriteLine($"Maximum custom DS guides: median={frames[60]:F3} p95={frames[114]:F3} ms; allocations={(GC.GetAllocatedBytesForCurrentThread() - allocated) / 120 / 1024} KiB/frame");
        }
        view.NewProject();
        return 0;
    }
    public static int Run()
    {
        foreach (var (count, sliders) in new[] { (1000, false), (10000, false), (1000, true) })
        {
            var doc = new MapDocument { IsDemo = false, DurationMs = count * 500 + 10000 };
            for (int i = 0; i < count; i++)
            {
                if (!sliders) doc.Fruits.Add(new Fruit { X = 100 + i % 4 * 70, TimeMs = 1000 + i * 500 });
                else
                {
                    var track = new CurveTrack { Kind = CurveKind.Linear };
                    track.Nodes.Add(new Anchor { TimeMs = 1000 + i * 500, X = 100 });
                    track.Nodes.Add(new Anchor { TimeMs = 1250 + i * 500, X = 180 });
                    doc.Tracks.Add(track);
                }
            }
            var view = new EditorView(); var canvas = new CountCanvas(); view.LoadDocument(doc);
            void Render() => view.Render(canvas, 1440, 900);
            Render(); view.UpdateTransport(1000, doc.DurationMs, true, false, false, null, "fixture.ogg"); Render();
            var p = view.PlayfieldBounds;
            float X(double x) => p.X + (float)(x / 512 * p.Width);
            float Y(double t) => p.Bottom - (float)((t - view.ViewStartMs) * view.PixelsPerMs);
            for (int i = 0; i < 3000 && view.StarRatingsRefreshing; i++) { _ = view.CurrentStarRating; Thread.Sleep(10); }
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew(); view.PointerDown(X(100), Y(1000), 0, false, false); double down = watch.Elapsed.TotalMilliseconds;
            double conversionMs = 0, drawMs = 0, moveMs = 0;
            for (int i = 0; i < 20; i++)
            {
                watch.Restart(); view.PointerMove(X(120 + i % 8), Y(1000), false, false); moveMs += watch.Elapsed.TotalMilliseconds;
                watch.Restart(); _ = view.Conversion; conversionMs += watch.Elapsed.TotalMilliseconds;
                watch.Restart(); Render(); double draw = watch.Elapsed.TotalMilliseconds; drawMs += draw;
            }
            view.PointerUp(X(120), Y(1000), 0);
            double movedX = sliders ? view.Document.Tracks[0].Nodes[0].X : view.Document.Fruits[0].X;
            if (Math.Abs(movedX - 120) > 0.01) throw new Exception("Benchmark did not drag the target object.");
            Console.WriteLine($"{count} {(sliders ? "sliders" : "fruits")}: down={down:F2} ms, drag move={moveMs / 20:F2} conversion={conversionMs / 20:F2} draw={drawMs / 20:F2} ms/frame; draw commands={canvas.Commands}; allocated={(GC.GetAllocatedBytesForCurrentThread()-bytes)/20/1024:F0} KiB/frame");
            view.KeyDown(70, false, false);
            view.Performance.Enabled = true;
            watch.Restart(); view.PointerDown(X(490), Y(1100), 0, false, false); view.PointerUp(X(490), Y(1100), 0); Render();
            Console.WriteLine($"  Add + render={watch.Elapsed.TotalMilliseconds:F2} ms");
            if (view.Performance.Drain() is { } report) Console.WriteLine($"  {report}");
            view.Performance.Enabled = false;
            if (view.Document.Fruits.Count != (sliders ? 1 : count + 1)) throw new Exception("Benchmark did not add a fruit.");
            view.KeyDown(90, true, false);
            if (view.Document.Fruits.Count != (sliders ? 0 : count)) throw new Exception("Large-map add undo failed.");
            view.KeyDown(90, true, false);
            double restoredX = sliders ? view.Document.Tracks[0].Nodes[0].X : view.Document.Fruits[0].X;
            if (Math.Abs(restoredX - 100) > 0.01) throw new Exception("Large-map drag undo failed.");
            view.NewProject();
        }
        return 0;
    }
    private sealed class CountCanvas : ICanvas
    {
        public int Commands;
        public void Fill(Rect r,uint c,float radius=0, float opacity = 1) { if(r.X==0 && r.Y==0) Commands=0; Commands++; }
        public void Stroke(Rect r,uint c,float width=1,float radius=0)=>Commands++;
        public void Line(float x,float y,float x2,float y2,uint c,float width=1,float opacity=1)=>Commands++;
        public void Circle(float x,float y,float radius,uint c,bool filled=true,float width=1,float opacity=1)=>Commands++;
        public void Text(string t,float x,float y,float size,uint c,float maxWidth=10000,bool bold=false)=>Commands++;
        public bool Image(string p,Rect r,uint tint=0xFFFFFF,Rect? source=null,float opacity=1) { Commands++;return false; }
        public void Clip(Rect r) { }
        public void Unclip() { }
    }
}
