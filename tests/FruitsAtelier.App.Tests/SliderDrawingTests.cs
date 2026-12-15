using FruitsAtelier.App.Editor;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class SliderDrawingTests
{
    private sealed class Clock : TimeProvider
    {
        public long Now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Now;
    }

    public static void Run()
    {
        ProfileAndFlow();
        StrokeAndHistory();
        StrokeNavigation(false);
        StrokeNavigation(true);
        DrawingSettings();
        CircleFlow();
        TurningFlow();
        FlowIntervalBoundary();
        FlowStart();
        FlowForecast();
        SelectionForecast();
        FlowLimits();
        foreach (var mode in Enum.GetValues<SliderEditingMode>()) GuidedPlacement(mode);
        foreach (bool lazer in new[] { false, true })
        {
            StraightPlacement(SliderEditingMode.OsuLegacy, lazer);
            StraightPlacement(SliderEditingMode.PenTool, lazer);
            StraightPlacement(null, lazer);
            StraightPlacement(SliderEditingMode.OsuLegacy, lazer, alt: true);
            StraightPlacement(SliderEditingMode.PenTool, lazer, alt: true);
        }
        FlowLayout();
    }

    private static void ProfileAndFlow()
    {
        CurveTrack Line(double duration)
        {
            var t = new CurveTrack();
            t.Nodes.Add(new Anchor { X = 100 });
            t.Nodes.Add(new Anchor { X = 200, TimeMs = duration });
            return t;
        }
        var source = Line(500);
        source.Nodes[^1].X = 100;
        var fixedWidth = new SliderDrawingOptions { CurveSnap = true, Locked = true, FlowSnap = true };
        SliderDrawing.Apply(source, fixedWidth, null, (.5, -.3));
        var preset = CurvePreset.Sample(source);
        foreach (bool scale in new[] { false, true })
        foreach (bool mirror in new[] { false, true })
        {
            var t = Line(1000);
            var opts = fixedWidth with { Mirror = mirror, Presets = [preset with { Proportional = scale }] };
            SliderDrawing.Apply(t, opts, null, (.1, .3));
            Near(150 + (mirror ? -1 : 1) * (scale ? 64 : 32), CurveMath.PositionAtTime(t, 500));
            Check(t.Nodes.Count == 2, "A single smooth arc gained unnecessary anchors.");
        }
        foreach (int side in new[] { -1, 1 })
        {
            var t = Line(1000);
            var hint = preset.Offsets.Select(x => x * .25 * side).ToArray();
            SliderDrawing.Apply(t, fixedWidth, hint, (.3, .5));
            Near(150 + 32 * side, CurveMath.PositionAtTime(t, 500));
        }
        var wave = new SliderDrawingOptions { CurveSnap = true, Locked = true, Selected = 2 };
        var mirrored = Line(500);
        SliderDrawing.Apply(mirrored, wave, wave.Presets[2].Offsets.Select(x => -x).ToArray(), default);
        for (int i = 0; i < SliderDrawing.Count; i++)
        {
            double u = (double)i / (SliderDrawing.Count - 1);
            double expected = 100 + 100 * u - wave.Presets[2].Offsets[i];
            Check(Math.Abs(CurveMath.PositionAtTime(mirrored, 500 * u) - expected) <= .25,
                "The locked S bend deviated from the reflected profile beyond the fitting tolerance.");
        }
        var both = Line(500);
        SliderDrawing.Apply(both, new() { FlowSnap = true }, null, (.33, -.2));
        Near(.33, both.Nodes[0].HandleOut.X / both.Nodes[0].HandleOut.TimeMs);
        Near(-.2, both.Nodes[^1].HandleIn.X / both.Nodes[^1].HandleIn.TimeMs);
        var adjoining = new DistanceSnap.Reference(both.Id, new(0, 100), new(500, 200), 1, 0);
        var contact = SliderDrawing.Slopes(new(500, 200), new(1000, 100), [adjoining],
            FlowDirection.Incoming, new Dictionary<Guid, CurveTrack> { [both.Id] = both });
        Near(-.2, contact.In ?? 0);
        both.SpanCount = 2;
        contact = SliderDrawing.Slopes(new(1000, 100), new(1500, 100), [adjoining with { End = new(1000, 100) }],
            FlowDirection.Incoming, new Dictionary<Guid, CurveTrack> { [both.Id] = both });
        Near(-.33, contact.In ?? 0);
        var noisy = Enumerable.Range(0, 33).Select(i => new MapPoint(i * 25, 256 + 60 * Math.Sin(i * Math.PI / 16)
            + (i % 2 == 0 ? 0 : 6))).ToArray();
        var smooth = SliderDrawing.Stroke(noisy, new(), true);
        Check(smooth[8] > 45 && smooth[24] < -45 && Math.Abs(smooth[9] - smooth[8]) < 3,
            "Smoothing lost a reversal or retained high-frequency noise.");
    }

    private static void StrokeAndHistory()
    {
        var clock = new Clock();
        var ui = new Ui(timeProvider: clock);
        ui.LoadDocument(new MapDocument { DurationMs = 8000 });
        var before = ui.View.Document.DeepClone();
        Hover(ui); ui.ClickText(L.Get("pencil.free"));
        Check(ui.View.FreehandPlacement && ui.View.ActiveTool == "Slider", "Freehand did not activate.");
        ui.ClickMap(1000, 200);
        Check(before.ContentEquals(ui.View.Document), "A click committed an empty stroke.");
        ui.DownMap(1000, 200); ui.MoveMap(1500, 260); ui.MoveMap(1400, 250);
        ui.Key(27);
        Check(before.ContentEquals(ui.View.Document) && !ui.View.WantsCapture, "Escape left a stroke active.");
        ui.DownMap(1000, 200);
        for (int i = 1; i <= 20; i++) ui.MoveMap(1000 + i * 50, 200 + 60 * Math.Sin(i * Math.PI / 20));
        Check(ui.View.Conversion.Objects.Any(o => o.TimeMs > 1000), "The draft has no generated events.");
        clock.Now += 350; ui.Paint();
        ui.UpMap(2000, 200);
        DraftConversionTests.Wait(ui);
        var track = ui.View.Document.Tracks.Single();
        Near(1000, track.Nodes[0].TimeMs); Near(2000, track.Nodes[^1].TimeMs);
        Check(track.Nodes.Count == 2 && CurveMath.PositionAtTime(track, 1500) > 240, "Hold did not produce one smooth arc.");
        Check(OsuBeatmapWriter.Serialize(ui.View.Document, ui.View.CompensateTinyDroplets).ObjectSequenceMatches,
            "Freehand output did not round trip.");
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        Check(before.ContentEquals(ui.View.Document), "Freehand was not one undo step.");
        ui.Key('Y', ctrl: true); DraftConversionTests.Wait(ui);
        Check(ui.View.Document.Tracks.Single().Id == track.Id, "Redo lost the stroke.");
    }

    private static void StrokeNavigation(bool lazer)
    {
        var clock = new Clock();
        var ui = new Ui(timeProvider: clock);
        var view = ui.View;
        ui.LoadDocument(new MapDocument { DurationMs = 8000 });
        view.LibrarySettings.LazerEditing = lazer;
        view.SetFreehandPlacement(); ui.Key('B');
        var before = view.Document.DeepClone();
        ui.DownMap(250, 200); ui.MoveMap(500, 330);
        var p = ui.ScreenAt(500, 330);
        var track = view.Document.Tracks.Single();
        void Wheel(float delta, bool shift = false, bool alt = false)
        {
            view.Wheel(p.X, p.Y, delta, false, shift, alt);
            clock.Now += 150; ui.Paint();
            clock.Now += 150; ui.Paint();
        }
        double start = view.PlayheadMs;
        Wheel(-120);
        double step = view.PlayheadMs - start;
        Check(step > 0 && view.WantsCapture, "Wheel did not seek during Freehand.");
        Near(250, track.Nodes[0].TimeMs); Near(500 + step, track.Nodes[^1].TimeMs);
        Wheel(-120, shift: true);
        Near(500 + 5 * step, track.Nodes[^1].TimeMs);
        Wheel(120);
        Near(500 + 4 * step, track.Nodes[^1].TimeMs);
        var drawn = view.Document.DeepClone();
        double scale = view.PixelsPerMs;
        Wheel(-120, alt: true);
        Check(view.PixelsPerMs < scale && drawn.ContentEquals(view.Document), "Zoom changed the stroke.");
        view.PointerMove(p.X, p.Y, false, false);
        view.PointerUp(p.X, p.Y, 0); DraftConversionTests.Wait(ui);
        Check(!view.WantsCapture && drawn.ContentEquals(view.Document), "Release resampled a stationary pointer after zoom.");
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        Check(before.ContentEquals(view.Document), "Navigation split the Freehand undo step.");
        ui.DownMap(750, 200); ui.MoveMap(875, 330);
        scale = view.PixelsPerMs;
        ui.Key(189); clock.Now += 250; ui.Paint();
        Check(view.PixelsPerMs < scale, "The canvas speed shortcut was blocked.");
        ui.MoveMap(1000, 160);
        Near(1000, view.Document.Tracks.Single().Nodes[^1].TimeMs);
        ui.Key(27);
        Check(before.ContentEquals(view.Document), "Escape left a navigated stroke behind.");
    }

    private static void GuidedPlacement(SliderEditingMode mode)
    {
        var map = new MapDocument { DurationMs = 8000 };
        map.Fruits.Add(new Fruit { TimeMs = 0, X = 55 });
        map.Fruits.Add(new Fruit { TimeMs = 250, X = 85 });
        map.Fruits.Add(new Fruit { TimeMs = 500, X = 100 });
        var ui = new Ui(); ui.LoadDocument(map); ui.View.SetSliderEditingMode(mode);
        ui.View.SetDrawingOptions(new() { FlowSnap = true });
        ui.Key('B'); ui.ClickMap(1000, 200);
        var end = ui.ScreenAt(2000, 200);
        ui.MoveMap(2000, 200);
        ui.View.PointerDown(end.X, end.Y, 2, false, false);
        ui.View.PointerUp(end.X, end.Y, 2); DraftConversionTests.Wait(ui);
        var track = ui.View.Document.Tracks.Single();
        Near(250, CurveMath.PositionAtTime(track, 1500));
        Near(.2, track.Nodes[0].HandleOut.X / track.Nodes[0].HandleOut.TimeMs);
    }

    private static void StraightPlacement(SliderEditingMode? mode, bool lazer, bool alt = false)
    {
        var map = new MapDocument { DurationMs = 8000 };
        map.Fruits.Add(new Fruit { TimeMs = 0, X = 55 });
        map.Fruits.Add(new Fruit { TimeMs = 250, X = 85 });
        map.Fruits.Add(new Fruit { TimeMs = 500, X = 100 });
        var ui = new Ui();
        ui.View.LibrarySettings.LazerEditing = lazer;
        ui.LoadDocument(map);
        var view = ui.View;
        if (mode is { } pointMode) view.SetSliderEditingMode(pointMode);
        else view.SetFreehandPlacement();
        view.SetDrawingOptions(new() { FlowSnap = true });
        ui.Key('B');
        if (mode is null)
        {
            ui.DownMap(1000, 200); ui.MoveMap(1250, 230); ui.MoveMap(1500, 240); ui.MoveMap(1750, 230);
        }
        else ui.ClickMap(1000, 200);
        ui.MoveMap(2000, 200);
        void Modifier(bool pressed)
        {
            if (alt) view.SetModifiers(pressed, false);
            else if (pressed) view.KeyDown(17, true, false);
            else view.KeyUp(17);
            ui.Paint();
        }
        double Midpoint()
        {
            var current = view.Document.Tracks.Single();
            return CurveMath.PositionAtTime(current, (current.Nodes[0].TimeMs + current.Nodes[^1].TimeMs) / 2);
        }
        if (mode != SliderEditingMode.PenTool)
        {
            var preview = view.Document.Tracks.Single();
            double curved = Midpoint();
            double straight = (preview.Nodes[0].X + preview.Nodes[^1].X) / 2;
            Check(curved - straight > 45, "Missing curved preview.");
            if (mode is null)
            {
                view.SetModifiers(true, false); ui.Paint();
                Check(Midpoint() > straight + 20 && Midpoint() < curved - 5, "Alt did not preserve the Freehand stroke.");
                view.SetModifiers(false, false); ui.Paint();
                Near(curved, Midpoint());
            }
            Modifier(true);
            Near(straight, Midpoint());
            Modifier(false);
            Near(curved, Midpoint());
        }
        Modifier(true);
        var tail = ui.ScreenAt(2000, 200);
        if (mode is null) ui.UpMap(2000, 200);
        else
        {
            view.PointerDown(tail.X, tail.Y, 2, false, !alt);
            view.PointerUp(tail.X, tail.Y, 2);
        }
        Modifier(false); DraftConversionTests.Wait(ui);
        var track = view.Document.Tracks.Single();
        Check(track.Nodes.Count == 2 && CurveMath.SegmentKind(track, 0) == CurveKind.Linear,
            $"{(alt ? "Alt" : "Ctrl")} failed to keep a straight segment in {mode?.ToString() ?? "Freehand"}, lazer={lazer}.");
        Near((track.Nodes[0].X + track.Nodes[1].X) / 2, Midpoint());
        Check(view.LibrarySettings.SliderDrawing.FlowSnap, "Modifier disabled Flow Snap.");
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        Check(view.Document.Tracks.Count == 0 && view.Document.Fruits.Count == 3, "Straight placement split the undo step.");
        if (mode is not null)
        {
            ui.Key('B'); ui.ClickMap(1000, 200); Modifier(true); ui.ClickMap(2000, 200, ctrl: !alt);
            Modifier(false); ui.MoveMap(2000, 200); ui.Key(13); DraftConversionTests.Wait(ui);
            Check(CurveMath.SegmentKind(view.Document.Tracks.Single(), 0) == CurveKind.Linear,
                "Releasing the modifier before Enter changed the placed straight segment.");
        }
    }

    private static void FlowLimits()
    {
        var filtered = new SliderDrawingOptions { FlowSnap = true };
        var options = filtered with { IgnoreHyperJumps = false };
        var context = HyperDashCalculator.CreateContext(5);
        static DistanceSnap.Reference Fruit(int t, int x) => new(Guid.NewGuid(), new(t, x), new(t, x), 0, 0);
        var incoming = SliderDrawing.Slopes(new(1000, 200), new(1500, 200),
            [Fruit(500, 100), Fruit(1625, 500)], FlowDirection.Both, movement: context);
        Check(incoming is (.2, null), "An outgoing hyper jump hid the normal incoming guide.");
        var outgoing = SliderDrawing.Slopes(new(1000, 200), new(1500, 200),
            [Fruit(875, 0), Fruit(2000, 300)], FlowDirection.Both, movement: context);
        Check(outgoing is (null, .2), "An incoming hyper jump hid the normal outgoing guide.");
        DistanceSnap.Reference[] fast = [Fruit(625, 80), Fruit(750, 110), Fruit(875, 230)];
        Near(440, SliderDrawing.FlowX(1000, fast, FlowDirection.Incoming)!.Value);
        Check(SliderDrawing.FlowX(1000, fast, FlowDirection.Incoming, movement: context) == null,
            "A fruit was projected across a hyper jump.");
        Near(210, SliderDrawing.FlowX(1000, [Fruit(625, 75), Fruit(750, 115), Fruit(875, 160)], FlowDirection.Incoming, movement: context)!.Value);

        var shortStroke = new Ui();
        var source = new MapDocument { DurationMs = 8000 };
        source.Fruits.Add(new() { TimeMs = 500, X = 100 });
        shortStroke.LoadDocument(source);
        shortStroke.View.SetFreehandPlacement();
        shortStroke.View.SetDrawingOptions(options);
        shortStroke.Key('B'); shortStroke.DownMap(1000, 200); shortStroke.MoveMap(1125, 230); shortStroke.UpMap(1250, 200);
        DraftConversionTests.Wait(shortStroke);
        Check(CurveMath.PositionAtTime(shortStroke.View.Document.Tracks.Single(), 1125) > 220,
            "The half-beat cutoff reshaped a manual Freehand stroke.");

        foreach (var mode in Enum.GetValues<SliderEditingMode>())
        {
            Place(1125, options, false);
            Place(1250, options, false);
            Place(1375, options, true);
            Place(1375, options, false, fresh: true);
            Place(1250, options with { SkipSliderBeats = 0 }, true);
            Place(1375, filtered, false, hyper: true);
            Place(1375, options, true, hyper: true);
            Place(1375, filtered, false, tempoChange: true);
            Place(1250, options, false, lazer: true);
            Place(1375, options, true, lazer: true);

            void Place(int tail, SliderDrawingOptions settings, bool curved, bool hyper = false, bool tempoChange = false,
                bool lazer = false, bool fresh = false)
            {
                var map = new MapDocument { DurationMs = 8000 };
                if (!fresh) map.Fruits.Add(new Fruit { TimeMs = hyper ? 375 : 0, X = 55 });
                map.Fruits.Add(new Fruit { TimeMs = hyper ? 625 : 250, X = 85 });
                map.Fruits.Add(new Fruit { TimeMs = hyper ? 875 : 500, X = hyper ? 0 : 100 });
                if (tempoChange) map.TimingPoints.Add(new() { TimeMs = 1125, BeatLengthMs = 1000 });
                var ui = new Ui(); ui.View.LibrarySettings.LazerEditing = lazer;
                ui.LoadDocument(map); ui.View.SetSliderEditingMode(mode);
                ui.View.SetDrawingOptions(settings);
                ui.Key('B'); ui.ClickMap(1000, 200);
                ui.MoveMap(1500, 200); ui.MoveMap(tail, 200);
                var end = ui.ScreenAt(tail, 200);
                ui.View.PointerDown(end.X, end.Y, 2, false, false);
                ui.View.PointerUp(end.X, end.Y, 2); DraftConversionTests.Wait(ui);
                var track = ui.View.Document.Tracks.Single();
                Near(tail, track.Nodes[^1].TimeMs);
                Check((CurveMath.SegmentKind(track, 0) != CurveKind.Linear) == curved,
                    $"Flow limit failed in {mode}, tail={tail}, hyper={hyper}, tempo change={tempoChange}, expected curve={curved}.");
            }
        }
    }

    private static void FlowLayout()
    {
        foreach (var (width, height) in new[] { (1440, 900), (980, 664), (980, 620), (760, 580) })
        foreach (bool speed in new[] { false, true })
        {
            var ui = new Ui(false);
            var map = new MapDocument { DurationMs = 8000 };
            double[] presets = [.01, .11, .21, .31, 1.23, 1.99, 2.22, 2.99];
            map.DistanceSnapRatios.AddRange(presets);
            ui.View.LibrarySettings.LazerEditing = ui.View.LibrarySettings.LazerSpeedDistanceSnap = speed;
            ui.View.LibrarySettings.LazerDistanceCustomSpeeds = presets;
            ui.LoadDocument(map); ui.Resize(width, height); ui.View.OpenDistanceSnapDialog(); ui.Paint();
            var flow = ui.View.FlowSnapToggleBounds;
            var collinear = ui.Canvas.Texts.Single(t => t.Value == L.Get("ds.collinear"));
            var caption = ui.Canvas.Texts.Single(t => t.Value == L.Get("pencil.flow"));
            var hyper = ui.Canvas.Texts.Single(t => t.Value == L.Get("pencil.ignoreHyper"));
            var skip = ui.Canvas.Texts.Single(t => t.Value == L.Get("pencil.skipSlider"));
            var right = ui.View.ObjectSnapToggleBounds;
            Check(caption.Bold && collinear.Bold && flow.X == collinear.X && flow.Y == right.Y
                && ui.Canvas.Lines.Any(l => l.X1 == flow.X && l.X2 < right.X && l.Y1 > collinear.Y + 12 && l.Y1 < flow.Y)
                && hyper.X == flow.X && skip.X == flow.X && hyper.Y > flow.Bottom && skip.Y > hyper.Y + 20
                && skip.Y + 12 < ui.View.DistanceSnapDialogBounds.Bottom - 48,
                $"Flow Snap section misplaced at {width}×{height}, speed={speed}.");
            int mapPreferences = ui.View.LibrarySettings.MapEditingPreferences.Count;
            Check(ui.View.LibrarySettings.SliderDrawing is { FlowSnap: false, IgnoreHyperJumps: true, SkipSliderBeats: .5 },
                "Unexpected Flow Snap defaults.");
            ui.ClickText(L.Get("pencil.flow"));
            ui.ClickText(L.Get("pencil.ignoreHyper"));
            var plus = ui.Canvas.Texts.Single(t => t.Value == "+" && t.X < right.X && Math.Abs(skip.Y - t.Y) < 5);
            ui.Click(plus.X + 3, plus.Y + 4);
            ui.ClickText(L.Get("library.apply"));
            var saved = ui.View.LibrarySettings.SliderDrawing;
            Check(saved is { FlowSnap: true, IgnoreHyperJumps: false }
                && saved.SkipSliderBeats == 2d / 3, "Flow Snap controls did not save the selected values.");
            Check(ui.View.LibrarySettings.MapEditingPreferences.Count == mapPreferences,
                "Applying Flow Snap wrote a difficulty preference.");
        }
    }

    private static void TurningFlow()
    {
        static DistanceSnap.Reference Fruit(int t, int x) => new(Guid.NewGuid(), new(t, x), new(t, x), 0, 0);
        var slider = new DistanceSnap.Reference(Guid.NewGuid(), new(500, 355), new(750, 380), 0, 0);
        var circle = Fruit(1000, 308);
        foreach (var direction in new[] { FlowDirection.Incoming, FlowDirection.Both })
        {
            Near(139, SliderDrawing.FlowX(1250, [slider, circle], direction)!.Value);
            Near(139, SliderDrawing.FlowX(1250, [Fruit(250, 150), slider, circle], direction)!.Value);
            Near(139, SliderDrawing.FlowX(1250, [Fruit(500, 355), Fruit(750, 380), circle], direction)!.Value);
        }
        var reversed = slider with { Start = new(750, 380), End = new(1000, 355) };
        Near(139, SliderDrawing.FlowX(250, [Fruit(500, 308), reversed], FlowDirection.Outgoing)!.Value);
        Check(SliderDrawing.FlowX(1250, [slider, Fruit(1000, 405)], FlowDirection.Incoming) == null,
            "Collinear slider endpoints and a fruit created a turn.");
        Near(242, SliderDrawing.FlowX(1250, [Fruit(500, 356), Fruit(750, 394), Fruit(1000, 356)], FlowDirection.Incoming)!.Value);
        Near(270, SliderDrawing.FlowX(1250, [Fruit(500, 156), Fruit(750, 118), Fruit(1000, 156)], FlowDirection.Incoming)!.Value);

        var map = new MapDocument { DurationMs = 8000 };
        var line = new CurveTrack { Kind = CurveKind.Linear };
        line.Nodes.Add(new Anchor { TimeMs = 500, X = 355 });
        line.Nodes.Add(new Anchor { TimeMs = 750, X = 380 });
        map.Tracks.Add(line);
        map.Fruits.Add(new Fruit { TimeMs = 1000, X = 308 });
        var ui = new Ui(); ui.LoadDocument(map);
        var before = ui.View.Document.DeepClone();
        ui.View.SetDrawingOptions(new() { FlowSnap = true });
        ui.Key('F'); ui.MoveMap(1250, 155);
        var ring = ui.ScreenAt(1250, 139);
        Check(ui.Canvas.Circles.Any(c => !c.Filled && Math.Abs(c.X - ring.X) < .01 && Math.Abs(c.Y - ring.Y) < .01
            && Math.Abs(c.Opacity - .95f) < .01), "Flow preview missed the turn from the slider to the fruit.");
        ui.ClickMap(1250, 155);
        Near(139, ui.View.Document.Fruits.Last().X);
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        Check(before.ContentEquals(ui.View.Document), "Undo changed the source slider or fruit.");
    }

    private static void FlowIntervalBoundary()
    {
        var map = new MapDocument { DurationMs = 90000, BeatLengthMs = 342.85714285714, TimingOffsetMs = 427 };
        var timing = new TimingMap.Lookup(map);
        double head = timing.Snap(79626, 4), tail = timing.Snap(79969, 4);
        double circle = timing.Snap(80141, 4), next = timing.Snap(80312, 4);
        var slider = new DistanceSnap.Reference(Guid.NewGuid(), new(head, 344), new(tail, 448), 0, 0);
        var fruit = new DistanceSnap.Reference(Guid.NewGuid(), new(circle, 387), new(circle, 387), 0, 0);
        Near(250 + 2d / 3, SliderDrawing.IncomingFlow(next, [slider, fruit], null, timing)!.Value.XAt(next));
        var longer = slider with { Start = new(head - 1, 344) };
        Check(SliderDrawing.IncomingFlow(next, [longer, fruit], null, timing) == null,
            "A slider longer than twice the following gap started a forecast.");
    }

    private static void FlowStart()
    {
        var ui = new Ui();
        var map = new MapDocument { DurationMs = 9000, BeatLengthMs = 500 };
        ui.LoadDocument(map);
        ui.View.SetDrawingOptions(new() { FlowSnap = true });
        ui.Key('F');
        ui.ClickMap(250, 100); ui.MoveMap(500, 150);
        Check(!ui.View.FlowForecastNeedsRedraw, "A single fruit started a forecast.");
        ui.ClickMap(500, 150); ui.MoveMap(750, 213);
        Check(!ui.View.FlowForecastNeedsRedraw, "Two fruits started a forecast.");
        ui.ClickMap(750, 213);
        Near(213, ui.View.Document.Fruits[^1].X);
        ui.MoveMap(1000, 299);
        Check(ui.View.FlowForecastNeedsRedraw, "The first turn did not start a forecast.");
        ui.ClickMap(1000, 299);
        Near(289, ui.View.Document.Fruits[^1].X);
        ui.MoveMap(2625, 340);
        Check(!ui.View.FlowForecastNeedsRedraw, "A forecast carried across a gap.");
        ui.ClickMap(2625, 340); ui.ClickMap(2875, 300); ui.MoveMap(3125, 271);
        Check(!ui.View.FlowForecastNeedsRedraw, "A new pair reused the previous pattern.");
        ui.ClickMap(3125, 271);
        Near(271, ui.View.Document.Fruits[^1].X);
        ui.MoveMap(3375, 258);
        Check(ui.View.FlowForecastNeedsRedraw, "A fresh turn did not restart flow.");

        var timing = new TimingMap.Lookup(map);
        static DistanceSnap.Reference Fruit(int t, int x) => new(Guid.NewGuid(), new(t, x), new(t, x), 0, 0);
        foreach (int gap in new[] { 1500, 1501 })
        {
            DistanceSnap.Reference[] notes = [Fruit(0, 100), Fruit(gap, 150), Fruit(gap + 1000, 160)];
            Check(SliderDrawing.IncomingFlow(gap + 1250, notes, null, timing).HasValue == (gap == 1500),
                "Only gaps longer than three beats start a new pattern.");

            DistanceSnap.Reference[] pattern = [Fruit(0, 100), Fruit(250, 150), Fruit(500, 160), Fruit(500 + gap, 240)];
            var curves = new Dictionary<Guid, CurveTrack>();
            Check(SliderDrawing.SelectionFlow(1000, null, pattern, curves, timing).HasValue == (gap > 1500),
                "An offscreen note should block the visible end through the third beat.");
            Check(SliderDrawing.SelectionFlow(8000, 500 + gap, pattern, curves, timing).HasValue == (gap <= 1500),
                "A selection should only recall the preceding pattern within three beats.");
        }

        var slider = new CurveTrack { Kind = CurveKind.Linear };
        slider.Nodes.Add(new Anchor { TimeMs = 500, X = 110 });
        slider.Nodes.Add(new Anchor { TimeMs = 1000, X = 160 });
        map.Tracks.Add(slider);
        ui.LoadDocument(map); ui.Key('F'); ui.MoveMap(1250, 195);
        Check(ui.View.FlowForecastNeedsRedraw, "A single slider did not supply its exit direction.");
        ui.ClickMap(1250, 195);
        Near(185, ui.View.Document.Fruits.Single().X);

        SliderDrawing.Apply(slider, new() { FlowSnap = true }, null, (.2, 0));
        ui.LoadDocument(map); ui.Key('F'); ui.MoveMap(1250, 157);
        Check(ui.View.FlowForecastNeedsRedraw, "A single curved slider did not start a forecast.");
        ui.ClickMap(1250, 157);
        Near(147.5, ui.View.Document.Fruits.Single().X);
    }

    private static void FlowForecast()
    {
        var clock = new Clock();
        var ui = new Ui(timeProvider: clock);
        var map = new MapDocument { DurationMs = 8000, BeatLengthMs = 500 };
        map.Fruits.Add(new() { TimeMs = 250, X = 132 });
        map.Fruits.Add(new() { TimeMs = 500, X = 260.64 });
        map.Fruits.Add(new() { TimeMs = 750, X = 361.44 });
        map.Fruits.Add(new() { TimeMs = 1000, X = 421.92 });
        void Hover()
        {
            ui.LoadDocument(map);
            ui.View.SetDrawingOptions(new() { FlowSnap = true });
            ui.Key('F'); ui.MoveMap(1250, 450);
        }
        RecordingCanvas.Segment[] Dashes() => ui.Canvas.Lines.Where(l => l.Width == 2 && l.Opacity == .78f).ToArray();
        bool Ring() => ui.Canvas.Circles.Any(c => !c.Filled && Math.Abs(c.X - ui.ScreenAt(1250, 442.08).X) < .01
            && Math.Abs(c.Y - ui.ScreenAt(1250, 442.08).Y) < .01 && c.Opacity == .95f);
        void CheckEnd(double time)
        {
            var lines = Dashes();
            float y = ui.ScreenAt(time, 0).Y;
            Check(lines.Length > 1 && lines.All(l => l.Y1 >= l.Y2 && l.Y2 >= y - .01f) && lines[^1].Y2 < y + 7,
                $"Forecast did not stop at {time} ms.");
        }

        Hover();
        var first = Dashes();
        Check(ui.View.FlowForecastNeedsRedraw && Ring(), "Slowing from 1.05x to 0.63x should predict a further 0.21x.");
        CheckEnd(1500);
        Check(first.Any(l => l.X2 > l.X1) && first.Any(l => l.X2 < l.X1)
            && first.Zip(first.Skip(1)).Any(pair => pair.First.Y2 - pair.Second.Y1 > 2), "Expected a dashed arc through the turn.");
        clock.Now += 100; ui.Paint();
        Check(!Dashes().SequenceEqual(first) && Ring(), "A stationary pointer should animate the dashes and keep the target fixed.");
        ui.View.SetModifiers(true, false); ui.Paint();
        Check(!ui.View.FlowForecastNeedsRedraw && Dashes().Length == 0 && !Ring(), "Alt left an active forecast.");
        ui.View.SetModifiers(false, false); ui.MoveMap(1250, 0);
        Check(!ui.View.FlowForecastNeedsRedraw && !Ring(), "A hyper jump kept the forecast active.");
        ui.MoveMap(1250, 450); ui.ClickMap(1250, 450);
        Near(442.08, ui.View.Document.Fruits[^1].X);
        Check(ui.View.FlowForecastNeedsRedraw && Dashes().All(l => l.Y1 <= ui.ScreenAt(1250, 0).Y + .01),
            "The forecast did not advance after placing a fruit.");
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        Check(map.ContentEquals(ui.View.Document), "The guide changed the source pattern.");

        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500 });
        map.TimingPoints.Add(new() { TimeMs = 1250, BeatLengthMs = 250 });
        map.Fruits.Add(new() { TimeMs = 1875, X = 260 });
        Hover();
        Check(!ui.View.FlowForecastNeedsRedraw && !Ring(), "A fruit exactly three beats ahead allowed prediction.");
        map.Fruits[^1].TimeMs++;
        Hover();
        Check(ui.View.FlowForecastNeedsRedraw && Ring(), "A fruit beyond three beats suppressed prediction.");
        CheckEnd(1375);
        ui.Key('1');
        Check(!ui.View.FlowForecastNeedsRedraw && Dashes().Length == 0, "Select predicted from a single fruit after a gap.");

        map.TimingPoints.Clear();
        foreach (var (a, b, c, middle) in new[] { (433.92, 408.96, 311.04, 140.16), (384d, 350.4, 226.56, 12.48) })
        {
            map.Fruits.Clear();
            map.Fruits.Add(new() { TimeMs = 500, X = a });
            map.Fruits.Add(new() { TimeMs = 750, X = b });
            map.Fruits.Add(new() { TimeMs = 1000, X = c });
            Hover();
            ui.MoveMap(1250, middle + 12);
            CheckEnd(1500);
            var centre = ui.ScreenAt(1250, middle);
            var arc = Dashes();
            Check(arc.Any(l => l.X2 < ui.Plot.X - 10)
                && arc.Any(l => Math.Abs(l.Y1 - centre.Y) < 4 && Math.Abs(l.X1 - centre.X) < 10),
                "The one-beat arc changed its midpoint or stopped at the playfield edge.");
            ui.ClickMap(1250, middle + 12);
            Near(middle, ui.View.Document.Fruits[^1].X);
        }

        foreach (bool mirrored in new[] { false, true })
        {
            double X(double x) => mirrored ? 512 - x : x;
            map.Fruits.Clear();
            map.Fruits.Add(new() { TimeMs = 500, X = X(204) });
            map.Fruits.Add(new() { TimeMs = 750, X = X(164) });
            map.Fruits.Add(new() { TimeMs = 1000, X = X(92) });
            Hover();
            ui.MoveMap(1250, X(4));
            var outside = ui.ScreenAt(1250, X(-12));
            Check(ui.Canvas.Circles.Any(c => !c.Filled && c.Radius == 5 && Math.Abs(c.X - outside.X) < .01
                && Math.Abs(c.Y - outside.Y) < .01 && c.Opacity == .7f), "The out-of-bounds prediction lost its ring.");
            Check(Dashes().Any(l => mirrored ? l.X2 > ui.Plot.Right : l.X2 < ui.Plot.X), "The forecast stopped at the edge.");
            ui.ClickMap(1250, X(4));
            Near(X(4), ui.View.Document.Fruits[^1].X);
        }
    }

    private static void SelectionForecast()
    {
        var clock = new Clock();
        var ui = new Ui(timeProvider: clock);
        var map = new MapDocument { DurationMs = 8000, BeatLengthMs = 500 };
        map.Fruits.Add(new() { TimeMs = 250, X = 120 });
        map.Fruits.Add(new() { TimeMs = 500, X = 150 });
        map.Fruits.Add(new() { TimeMs = 750, X = 210 });
        RecordingCanvas.Segment[] Dashes() => ui.Canvas.Lines.Where(l => l.Width == 2 && l.Opacity == .78f).ToArray();
        ui.LoadDocument(map);
        ui.View.SetDrawingOptions(new() { FlowSnap = true });
        ui.Key('1');
        ui.View.PointerMove(0, 0, false, false); ui.Paint();
        var before = Dashes();
        Check(ui.View.FlowForecastNeedsRedraw && before.Length > 1
            && Math.Abs(before[0].Y1 - ui.ScreenAt(750, 210).Y) < .01
            && Math.Abs(before[^1].Y2 - ui.ScreenAt(1250, 0).Y) < 7, "Select did not forecast one beat from the visible end.");
        ui.MoveMap(250, 490);
        Check(before.SequenceEqual(Dashes()), "The pointer changed the Select forecast.");

        map.Fruits.Add(new() { TimeMs = 1000, X = 235 });
        map.Fruits.Add(new() { TimeMs = 1250, X = 305 });
        ui.LoadDocument(map);
        var latest = Dashes();
        Check(latest.Length > 1 && Math.Abs(latest[0].Y1 - ui.ScreenAt(1250, 305).Y) < .01, "Select did not follow the latest fruit.");
        ui.ClickMap(1000, 235);
        Check(before.SequenceEqual(Dashes()), "Selecting a fruit did not recover its original incoming guide.");
        ui.ClickMap(1250, 305);
        Check(!before.SequenceEqual(Dashes()), "Changing selection kept the old guide.");
        ui.ClickMap(1000, 235, ctrl: true);
        Check(ui.View.SelectedObjectIds.Count == 2 && before.SequenceEqual(Dashes()), "Select did not use the earliest selected fruit.");
        ui.View.SetModifiers(true, false); ui.Paint();
        Check(!ui.View.FlowForecastNeedsRedraw && Dashes().Length == 0, "Alt kept a selection forecast visible.");
        ui.View.SetModifiers(false, false); ui.Paint();
        Check(before.SequenceEqual(Dashes()), "Releasing Alt did not restore the selection forecast.");
        ui.ClickMap(2000, 400);
        Check(latest.SequenceEqual(Dashes()), "Clearing the selection did not restore the latest forecast.");
        ui.ClickMap(750, 210);
        Check(!ui.View.FlowForecastNeedsRedraw, "The selected fruit supplied its own turn.");
        Check(map.ContentEquals(ui.View.Document), "Reviewing the guide changed the map.");

        map.Fruits.RemoveRange(3, 2);
        var slider = new CurveTrack { Kind = CurveKind.Linear };
        slider.Nodes.Add(new() { TimeMs = 1000, X = 235 });
        slider.Nodes.Add(new() { TimeMs = 1500, X = 305 });
        map.Tracks.Add(slider);
        ui.LoadDocument(map); ui.SelectTrack(slider.Id);
        Check(before.SequenceEqual(Dashes()), "A selected slider did not use the guide before its head.");
        clock.Now += 100; ui.Paint();
        Check(ui.View.FlowForecastNeedsRedraw && !before.SequenceEqual(Dashes()), "The selection guide did not animate.");
        ui.View.SetDrawingOptions(new() { FlowSnap = false }); ui.Paint();
        Check(!ui.View.FlowForecastNeedsRedraw && Dashes().Length == 0, "Disabling Flow Snap left the selection guide active.");
    }

    private static void CircleFlow()
    {
        static DistanceSnap.Reference Fruit(int t, int x) => new(Guid.NewGuid(), new(t, x), new(t, x), 0, 0);
        DistanceSnap.Reference[] refs = [Fruit(500, 110), Fruit(1000, 160), Fruit(2000, 300), Fruit(2500, 340)];
        Check(SliderDrawing.FlowX(1500, refs, FlowDirection.Incoming) == null, "Two fruits started flow.");
        Near(260, SliderDrawing.FlowX(1500, refs, FlowDirection.Outgoing)!.Value);
        Near(232.5, SliderDrawing.FlowX(1500, refs, FlowDirection.Both)!.Value);
        Check(SliderDrawing.FlowX(500, refs, FlowDirection.Incoming) == null, "Flow used a same-time circle.");
        DistanceSnap.Reference[] turn = [Fruit(500, 370), Fruit(750, 256), Fruit(1000, 176)];
        Near(130, SliderDrawing.FlowX(1250, turn, FlowDirection.Incoming)!.Value);
        Near(130, SliderDrawing.FlowX(1250, turn, FlowDirection.Both)!.Value);
        Near(366.6667, SliderDrawing.FlowX(1500, [Fruit(500, 100), Fruit(1000, 260), Fruit(1250, 320)], FlowDirection.Incoming)!.Value);
        Near(130, SliderDrawing.FlowX(250, [Fruit(500, 176), Fruit(750, 256), Fruit(1000, 370)], FlowDirection.Outgoing)!.Value);
        Check(SliderDrawing.FlowX(1500, [Fruit(500, 100), Fruit(750, 150), Fruit(1250, 250)], FlowDirection.Incoming) == null,
            "Collinear fruits started flow.");
        Check(SliderDrawing.FlowX(1500, [Fruit(500, 30), Fruit(1000, 180), Fruit(1000, 130), Fruit(1250, 165)], FlowDirection.Incoming) == null,
            "Simultaneous fruits supplied a spurious turn.");
        var curved = new Ui();
        var arcMap = new MapDocument { DurationMs = 8000 };
        foreach (var point in turn) arcMap.Fruits.Add(new Fruit { TimeMs = point.Start.TimeMs, X = point.Start.X });
        curved.LoadDocument(arcMap);
        curved.View.SetDrawingOptions(new() { FlowSnap = true });
        curved.Key('F'); curved.MoveMap(1250, 145); curved.ClickMap(1250, 145);
        Near(130, curved.View.Document.Fruits.Last().X);
        curved.ClickMap(1500, 131);
        Near(118, curved.View.Document.Fruits.Last().X);
        curved.ClickMap(1750, 157);
        Near(140, curved.View.Document.Fruits.Last().X);
        for (int i = 0; i < 3; i++) { curved.Key('Z', ctrl: true); DraftConversionTests.Wait(curved); }
        Check(curved.View.Document.Fruits.Count == 3, "Undo changed the source pattern.");
        var slider = new CurveTrack();
        slider.Nodes.Add(new Anchor { TimeMs = 500, X = 100 });
        slider.Nodes.Add(new Anchor { TimeMs = 1000, X = 200 });
        SliderDrawing.Apply(slider, new() { FlowSnap = true }, null, (.3, .1));
        var source = new DistanceSnap.Reference(slider.Id, new(500, 100), new(1000, 200), 0, 0);
        var curves = new Dictionary<Guid, CurveTrack> { [slider.Id] = slider };
        Near(212.5, SliderDrawing.FlowX(1250, [source], FlowDirection.Incoming, curves)!.Value);
        slider.SpanCount = 2;
        Near(12.5, SliderDrawing.FlowX(1750, [source with { End = new(1500, 100) }], FlowDirection.Incoming, curves)!.Value);

        var ui = new Ui();
        var map = new MapDocument { DurationMs = 8000 };
        map.Fruits.Add(new Fruit { TimeMs = 0, X = 80 });
        map.Fruits.Add(new Fruit { TimeMs = 500, X = 110 });
        map.Fruits.Add(new Fruit { TimeMs = 1000, X = 160 });
        ui.LoadDocument(map);
        var before = ui.View.Document.DeepClone();
        void Configure(bool apply)
        {
            ui.View.OpenDistanceSnapDialog(); ui.Paint();
            ui.ClickText(L.Get("pencil.flow"));
            if (apply) ui.ClickText(L.Get("library.apply")); else ui.Key(27);
        }
        Configure(false);
        Check(!ui.View.LibrarySettings.SliderDrawing.FlowSnap,
            "Cancelling DS settings saved flow.");
        Configure(true);
        Check(ui.View.LibrarySettings.SliderDrawing is { FlowSnap: true, Direction: FlowDirection.Incoming, Strength: 50 },
            "DS settings did not enable flow.");
        Check(before.ContentEquals(ui.View.Document), "Flow settings changed beatmap content.");
        ui.Key('Y'); ui.Key('F'); ui.MoveMap(1500, 220);
        Check(ui.View.DistanceSnapEnabled, "DS was not enabled for the flow precedence check.");
        var target = ui.ScreenAt(1500, 230);
        bool Ring() => ui.Canvas.Circles.Any(c => !c.Filled && Math.Abs(c.X - target.X) < .01 && Math.Abs(c.Y - target.Y) < .01
            && Math.Abs(c.Opacity - .95f) < .01);
        Check(Ring(), "Flow preview did not mark the projected fruit position.");
        ui.View.SetModifiers(true, false); ui.Paint();
        Check(!Ring(), "Alt left the fruit prediction visible.");
        ui.ClickMap(1500, 220);
        Near(220, ui.View.Document.Fruits.Last().X);
        ui.View.SetModifiers(false, false);
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui); ui.MoveMap(1500, 220);
        Check(Ring(), "Flow Snap did not resume after releasing Alt.");
        ui.ClickMap(1500, 220);
        Near(230, ui.View.Document.Fruits.Last().X);
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        Check(before.ContentEquals(ui.View.Document), "Undo did not remove only the placed circle.");
        ui.ClickMap(1500, 350);
        Near(160, ui.View.Document.Fruits.Last().X);
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        ui.Key('Y');
        ui.View.LibrarySettings.ObjectSnap = true;
        ui.MoveMap(1250, 163);
        Check(ui.View.ObjectSnapTargetPoint?.X == 160, "Object alignment lost priority over flow.");
        ui.ClickMap(1250, 163);
        Near(160, ui.View.Document.Fruits.Last().X);
        ui.Key('Z', ctrl: true); DraftConversionTests.Wait(ui);
        ui.View.LibrarySettings.ObjectSnap = false;
        ui.ClickMap(1500, 350);
        Near(350, ui.View.Document.Fruits.Last().X);
        var speed = new Ui();
        var fastMap = new MapDocument { DurationMs = 3000 };
        fastMap.Fruits.Add(new Fruit { TimeMs = 0, X = 80 });
        fastMap.Fruits.Add(new Fruit { TimeMs = 125, X = 110 });
        fastMap.Fruits.Add(new Fruit { TimeMs = 250, X = 160 });
        speed.LoadDocument(fastMap);
        speed.View.LibrarySettings.LazerEditing = speed.View.LibrarySettings.LazerSpeedDistanceSnap = true;
        var previous = System.Text.Json.JsonSerializer.Deserialize<SliderDrawingOptions>(
            """{"FlowSnap":true,"Direction":1,"Strength":0,"SkipSliderBeats":0.25,"IgnoreHyperJumps":true}""")!;
        speed.View.SetDrawingOptions(previous);
        var saved = speed.View.LibrarySettings.SliderDrawing;
        Check(saved is { Direction: FlowDirection.Incoming, Strength: 50, IgnoreHyperJumps: true, SkipSliderBeats: .25 },
            "Flow Snap must use the fixed flow values and retain the two filters.");
        Near(24.5, saved.SnapTolerance);
        speed.Key('F'); speed.ClickMap(375, 219);
        Near(230, speed.View.Document.Fruits.Last().X);
    }

    private static void DrawingSettings()
    {
        var ui = new Ui();
        ui.LoadDocument(new MapDocument { DurationMs = 8000 });
        var before = ui.View.Document.DeepClone();
        ui.View.SetDrawingOptions(new() { CurveSnap = true, Locked = true, FlowSnap = true,
            IgnoreHyperJumps = false, SkipSliderBeats = .25 });
        Check(!ui.View.LibrarySettings.SliderDrawing.CurveSnap, "Curve Snap is enabled.");
        void Open()
        {
            ui.View.OpenSettings(); ui.Paint(); ui.ClickSettingsCategory("settings.mappingCanvas");
            var settings = ui.View.SettingsBounds;
            ui.View.Wheel(settings.X + 300, settings.Y + 200, -1200, false); ui.Paint();
        }
        ui.Resize(760, 580); Open();
        var r = ui.View.DrawingPreviewBounds;
        Check(r.Y > ui.View.SettingsBounds.Y + 116 && r.Bottom < ui.View.SettingsBounds.Bottom - 80, "Practice area outside settings.");
        ui.View.PointerDown(r.X + 20, r.Bottom - 30, 0, false, false);
        Check(ui.View.WantsCapture, "Practice area did not take pointer capture.");
        ui.View.PointerMove(r.Right - 40, r.Y + 75, false, false);
        ui.View.PointerUp(r.Right - 25, r.Y + 25, 0);
        ui.Paint(); ui.ClickText(L.Get("pencil.hold")); ui.Key(27);
        Check(ui.View.LibrarySettings.Freehand.Hold, "Closing settings saved draft settings.");
        Check(before.ContentEquals(ui.View.Document), "The preview changed the map.");
        Open();
        ui.ClickText(L.Get("pencil.hold"));
        string path = Path.GetFullPath("artifacts/tests/slider-drawing/freehand-settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ui.View.ApplySettings(path); ui.Key(27);
        var reloaded = LibrarySettings.Load(path);
        Check(!reloaded.Freehand.Hold && !ui.View.LibrarySettings.Freehand.Hold,
            "Freehand preferences were not retained.");
        Check(reloaded.SliderDrawing is { FlowSnap: true, IgnoreHyperJumps: false, SkipSliderBeats: .25 },
            "Reloading preferences reset the global Flow Snap filters.");
        ui.View.AddDifficulty(); ui.Paint();
        Check(!ui.View.LibrarySettings.Freehand.Hold, "Freehand settings did not follow a difficulty change.");
        ui.View.RequestViewPreference = () => ui.View.LibrarySettings.Save(path);
        ui.View.OpenDistanceSnapDialog(); ui.Paint();
        ui.ClickText(L.Get("pencil.ignoreHyper")); ui.ClickText(L.Get("library.apply"));
        Check(LibrarySettings.Load(path).SliderDrawing is { FlowSnap: true, IgnoreHyperJumps: true, SkipSliderBeats: .25 },
            "A second difficulty did not update the shared Flow Snap settings.");
        ui.LoadDocument(new MapDocument { DurationMs = 5000 });
        ui.View.OpenDistanceSnapDialog(); ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("pencil.beat", "1/4")), "Another project lost the slider cutoff.");
        ui.ClickText(L.Get("pencil.flow")); ui.Key(27);
        Check(ui.View.LibrarySettings.SliderDrawing.FlowSnap, "Cancelling a new project's edits changed global Flow Snap.");
    }

    private static void Hover(Ui ui)
    {
        var b = ui.View.ToolButtonBounds[2];
        ui.View.PointerMove(b.X + 8, b.Y + 8, false, false); ui.Paint();
    }

    private static void Near(double expected, double actual)
        => Check(Math.Abs(expected - actual) < .01, $"Expected {expected}, got {actual}.");
    private static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
