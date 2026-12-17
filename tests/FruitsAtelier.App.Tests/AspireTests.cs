using FruitsAtelier.Core;
using FruitsAtelier.App.Editor;
using L = FruitsAtelier.Localization.Strings;

internal static class AspireTests
{
    public static void Performance()
    {
        var map = new MapDocument { DurationMs = 410000 };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500 });
        map.TimingPoints.Add(new() { TimeMs = 200000, BeatLengthMs = 400 });
        for (int i = 0; i < 400; i++)
        {
            int t = 5000 + i * 1000;
            var slider = new ImportedSlider { X = 128, TimeMs = t, Y = 192, PathType = 'L', PixelLength = 128 };
            slider.ControlPoints.AddRange([new(128, 192), new(256, 192)]);
            map.ImportedSliders.Add(slider);
            map.Fruits.Add(new() { TimeMs = t + 500, X = 330 });
            if (i % 20 == 0) map.BananaShowers.Add(new() { TimeMs = t + 600, EndTimeMs = t + 900 });
        }
        var objects = OsuBeatmapWriter.Serialize(map).PlayableObjects;
        foreach (bool dodge in new[] { false, true })
        {
            var ui = new Ui(false);
            ui.View.LibrarySettings.ExperimentalAspireMapping = true;
            Measure("cold load", 1, _ => ui.LoadDocument(map.DeepClone()));
            var initial = ui.View.Document.DeepClone();
            Measure("route", 1, _ => GC.KeepAlive(dodge ? CatchAutoPreview.Dodge(objects, 5) : new CatchAutoPreview(objects, 5)));
            if (dodge)
            {
                ui.ClickText(L.Get("aspire.mode"));
                ui.ClickText(L.Get("aspire.dtb"));
            }
            else ui.Key('F');
            ui.OpenPreview();
            for (int i = 0; i < 10; i++) ui.MoveMap(1500, 250 + i);
            var p = ui.ScreenAt(1500, 256);
            Measure("dispatch", 100, i => ui.View.PointerMove(p.X + i % 10, p.Y, false, false));
            Measure("paint", 100, _ => ui.Paint());
            Measure("hover + paint", 100, i => ui.MoveMap(1500, 250 + i % 10));
            Measure("commit", 1, _ =>
            {
                ui.View.PointerDown(p.X, p.Y, 0, false, false);
                ui.View.PointerUp(p.X, p.Y, 0);
            });
            Measure("first paint after commit", 1, _ => ui.Paint());
            Check(ui.View.Document.Fruits.Count > map.Fruits.Count, "Benchmark did not place a row");
            ui.Key('Z', ctrl: true);
            Check(ui.View.Document.ContentEquals(initial), "Benchmark undo");

            if (dodge)
            {
                ui.Key('B');
                ui.DownMap(1000, 200); ui.MoveMap(1250, 310); ui.UpMap(1250, 310);
                for (int i = 0; i < 10; i++) ui.MoveMap(2000, 220 + i);
                var tail = ui.ScreenAt(2000, 220);
                Measure("corridor dispatch", 100, i => ui.View.PointerMove(tail.X + i % 10, tail.Y, false, false));
                Measure("corridor paint", 100, _ => ui.Paint());
                Measure("corridor hover + paint", 100, i => ui.MoveMap(2000, 220 + i % 10));
                Measure("corridor commit", 1, _ => ui.View.PointerDown(tail.X, tail.Y, 2, false, false));
                ui.View.PointerUp(tail.X, tail.Y, 2);
                Measure("first paint after corridor", 1, _ => ui.Paint());
                Check(ui.View.Document.Tracks.Count == 2, "Benchmark corridor " + ui.View.StatusMessage);
                ui.Key('1'); ui.DownMap(2000, 220);
                for (int i = 0; i < 10; i++) ui.MoveMap(2000, 240 + i);
                Measure("corridor drag + paint", 100, i => ui.MoveMap(2000, 240 + i % 10));
                ui.Key(27);
                ui.Key('Z', ctrl: true);
                Check(ui.View.Document.ContentEquals(initial), "Benchmark corridor undo");

                ui.ClickText(L.Get("aspire.draw"));
                ui.DownMap(1000, 64); ui.MoveMap(2600, 64); ui.MoveMap(2600, 448); ui.UpMap(1000, 448);
                ui.Key('1'); ui.DownMap(1800, 64);
                for (int i = 0; i < 10; i++) ui.MoveMap(1800, 128 + i);
                var handle = ui.ScreenAt(1800, 128);
                Measure("fill bend dispatch", 100, i => ui.View.PointerMove(handle.X + i % 10, handle.Y, false, false));
                Measure("fill bend paint", 100, _ => ui.Paint());
                Measure("fill bend commit", 1, _ => ui.View.PointerUp(handle.X, handle.Y, 0));
                Measure("first paint after bend", 1, _ => ui.Paint());
                Check(ui.View.Document.DtbGrids.Single().Fill!.Contours[0].Vertices[0].Control is not null, "Benchmark bends fill");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                Check(ui.View.Document.ContentEquals(initial), "Benchmark fill undo");

                var dense = initial.DeepClone();
                var element = new DtbElement(Guid.NewGuid(), DtbKind.Grid, 96, 64, DtbDistribution.Even, DtbSides.None, 4);
                var grid = new DtbGrid { Group = element.Group, Start = new(1000, 0), End = new(64875, 480) };
                dense.DtbGrids.Add(grid);
                var brush = new CurveTrack();
                grid.Cuts.Add(new(brush, 96, .15));
                for (int i = 0; i < 2048; i++) brush.Nodes.Add(new() { TimeMs = 1000 + i * 31.25, X = 256 });
                for (int i = 0; i < 512; i++)
                for (int x = 0; x < 512; x += 64)
                    (x == 256 ? grid.Hidden : dense.Fruits).Add(new() { TimeMs = 1000 + i * 125, X = x, Dtb = element });
                ui.LoadDocument(dense);
                if (!ui.View.AspireActive) ui.ClickText(L.Get("aspire.mode"));
                if (!ui.View.DodgeActive) ui.ClickText(L.Get("aspire.dtb"));
                ui.Key('1'); ui.ClickMap(1125, 256); ui.DownMap(1125, 256);
                var body = ui.ScreenAt(1125, 320);
                for (int i = 0; i < 10; i++) ui.MoveMap(1125, 320 + i);
                Measure("brush translation dispatch", 100, i => ui.View.PointerMove(body.X + i % 10, body.Y, false, false));
                Measure("brush translation paint", 100, _ => ui.Paint());
                Measure("brush translation + paint", 100, i => ui.MoveMap(1125, 320 + i % 10));
                ui.UpMap(1125, 320);
                Check(ui.View.Document.DtbGrids.Single().Hidden.All(f => f.X == 320)
                    && ui.View.Document.DtbGrids.Single().Hidden.Count == 512, "Benchmark translates dense brush");
                ui.Key('Z', ctrl: true);
                Check(ui.View.Document.DtbGrids.Single().Hidden.All(f => f.X == 256), "Benchmark brush undo");
            }

            void Measure(string label, int count, Action<int> action)
            {
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < count; i++) action(i);
                double elapsed = clock.Elapsed.TotalMilliseconds / count;
                long allocated = (GC.GetAllocatedBytesForCurrentThread() - bytes) / count;
                Console.WriteLine($"DTB={dodge} {label}: {elapsed:F3}ms {allocated}B");
            }
        }
    }

    public static void Run()
    {
        CheckDodge();
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var ui = new Ui(false);
                var view = ui.View;
                view.LibrarySettings.ExperimentalAspireMapping = true;
                var map = new MapDocument { DurationMs = 10000, CircleSize = 5, BeatLengthMs = 500 };
                map.Fruits.Add(new() { TimeMs = 1000, X = 25 });
                ui.LoadDocument(map.DeepClone());
                CheckElements();
                CheckEditableFills();
                ui.ClickText(L.Get("aspire.mode"));
                Check(view.AspireActive && view.Document.ContentEquals(map), "Aspire is a view setting");
                ui.ClickText(L.Get("aspire.dtb"));
                Check(view.DodgeActive, "Enter DTB");
                ui.MoveMap(1000, 256);
                Check(view.Document.ContentEquals(map), "Hover does not edit");
                var whistle = view.AssistButtonBounds[1];
                ui.Click(whistle.X + 8, whistle.Y + 8);
                ui.ClickMap(1000, 256);
                ui.Click(whistle.X + 8, whistle.Y + 8);
                var fruits = view.Document.Fruits.Skip(1).ToArray();
                Check(fruits.Length == 8 && fruits.All(f => f.TimeMs == 1000 && Math.Abs(f.X - 256) >= 63.99)
                    && fruits.Min(f => f.X) == 0 && fruits.Max(f => f.X) == 512, "Default gap and row extents");
                Check(fruits.All(f => ObjectFlags.Sounds(view.Document, f.Id).Single() == 2)
                    && ObjectFlags.Sounds(view.Document, map.Fruits[0].Id).Single() == 0, "Apply sounds only to new notes");
                Check(OsuBeatmapWriter.Serialize(view.Document).ObjectSequenceMatches, "DTB row round trip");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(map), "Whole row undo");
                ui.Key('Y', ctrl: true); Check(view.Document.Fruits.Count == 9, "Whole row redo");
                ui.Key('Z', ctrl: true);
                ui.ClickMap(1500, 313);
                var row = view.Document.Fruits.Skip(1).Select(f => (int)Math.Round(f.X)).Order().ToArray();
                Check(row.SequenceEqual(new[] { 0, 57, 121, 185, 249, 377, 441, 505, 512 }),
                    "Same pitch on both sides, one extra fruit at a partial edge: " + string.Join(",", row));
                ui.Key('Z', ctrl: true);
                Adjust("aspire.gap", 128, true);
                Adjust("aspire.pitch", 64, false);
                ui.Key('B'); ui.ClickMap(1500, 280); ui.ClickMap(2000, 310); ui.Key(13);
                row = view.Document.Fruits.Where(f => f.TimeMs == 1500).Select(f => (int)Math.Round(f.X)).Order().ToArray();
                Check(row.SequenceEqual(new[] { 0, 44, 100, 156, 404, 460, 512 }),
                    "Corridor side fruits use the configured step from each wall: " + string.Join(",", row));
                ui.Key('Z', ctrl: true); ui.Key('F');
                ui.ClickText(L.Get("aspire.even"));
                ui.ClickMap(1500, 256);
                var right = view.Document.Fruits.Where(f => f.X > 256).OrderBy(f => f.X).ToArray();
                Check(Math.Abs(right[0].X - 324) < .01 && right[1].X - right[0].X < right[^1].X - right[^2].X,
                    "Wider gap and inner distribution");
                ui.Key('Z', ctrl: true);
                ui.ClickText(L.Get("aspire.inner"));
                ui.ClickMap(1500, 256);
                right = view.Document.Fruits.Where(f => f.X > 256).OrderBy(f => f.X).ToArray();
                Check(right[1].X - right[0].X > right[^1].X - right[^2].X, "Outer distribution");
                ui.Key('Z', ctrl: true);
                var gap = ui.Canvas.Texts.Single(t => t.Value == L.Get("aspire.gap", 136));
                ui.Click(gap.X + 5, gap.Y + 5);
                ui.Key('A', ctrl: true); ui.Type("103"); ui.Key(13);
                Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.gap", 103)) && view.Document.ContentEquals(map),
                    "Typed gap is independent of content history");
                ui.Key('B');
                ui.ClickMap(2000, 210); ui.MoveMap(2500, 290);
                Check(view.Document.Tracks.Count == 1 && view.Document.Fruits.Count == 1, "Centre draft only");
                ui.Key(27);
                Check(!view.WantsCapture && view.Document.ContentEquals(map), "Cancel corridor");
                ui.DownMap(2000, 210); ui.MoveMap(2250, 300); ui.UpMap(2250, 300);
                ui.ClickMap(3000, 210); ui.Key(13);
                CheckWalls("Pen", 2000, 3000);
                Check(CurveMath.PositionAtTime(view.Document.Tracks[0], 2500) > 165, "Pen handles bend the walls");
                var pen = view.Document.DeepClone();
                var penHead = pen.Tracks[0].Nodes[0];
                double handleTime = penHead.TimeMs + penHead.HandleOut.TimeMs;
                double handleX = penHead.X - pen.Tracks[0].Dtb!.OffsetX + penHead.HandleOut.X;
                ui.Key('1'); ui.ClickMap(penHead.TimeMs, penHead.X);
                ui.DownMap(handleTime, handleX); ui.MoveMap(handleTime, 120);
                Check(view.Document.ContentEquals(pen), "Pen control drag is a detached preview");
                ui.UpMap(handleTime, 120);
                Check(view.Document.Tracks.All(w => w.Nodes[0].HandleOut.X < -60)
                    && view.Document.Tracks.Select(t => t.Id).SequenceEqual(pen.Tracks.Select(t => t.Id)), "Rebend both walls " + view.StatusMessage);
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(pen), "Undo wall handles");
                ui.Key('B');
                ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(map), "Walls and row undo together");
                ui.ClickMap(2000, 4); ui.ClickMap(2500, 140); ui.Key(13);
                Check(view.Document.Tracks.Count == 1 && view.Document.Tracks[0].Nodes[0].X > 50
                    && view.Document.Tracks[0].Nodes[^1].TimeMs == 2500, "One wall at edge " + view.StatusMessage);
                ui.Key('Z', ctrl: true);
                ui.DownMap(2000, 80); ui.MoveMap(2250, 0); ui.UpMap(2250, 0);
                ui.ClickMap(3000, 80); ui.Key(13);
                Check(view.Document.Tracks.Count == 1 && view.Document.Tracks.Single().Nodes[0].X > 120,
                    "A wall that bows past the edge is omitted even when both endpoints fit");
                ui.Key('Z', ctrl: true);
                ui.ClickMap(2000, 4); ui.ClickMap(3000, 508); ui.Key(13);
                Check(view.Document.ContentEquals(map), "Two clipped walls leave the row untouched");
                view.SetSliderEditingMode(SliderEditingMode.OsuLegacy);
                ui.ClickMap(2000, 200); ui.ClickMap(2500, 240);
                var end = ui.ScreenAt(3000, 200);
                view.PointerDown(end.X, end.Y, 2, false, false); view.PointerUp(end.X, end.Y, 2); ui.Paint();
                CheckWalls("Legacy", 2000, 3000);
                Check(view.Document.Tracks.All(t => t.Nodes[0].OutgoingCurve is not null), "Keep Legacy controls");
                var legacy = view.Document.DeepClone();
                ui.Key('1'); ui.ClickMap(2000, 200);
                ui.DownMap(2500, 240); ui.MoveMap(2500, 166); ui.UpMap(2500, 166);
                Check(view.Document.Tracks.All(w => w.Nodes[0].OutgoingCurve!.Controls[0].Offset.X < -20),
                    "Rebend Legacy controls " + view.StatusMessage);
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(legacy), "Undo Legacy controls");
                ui.Key('Z', ctrl: true);
                var button = view.ToolButtonBounds[2];
                view.PointerMove(button.X + 8, button.Y + 8, false, false); ui.Paint();
                Check(!ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.walls") && t.X > button.Right),
                    "The corridor flyout only lists drawing modes and side fills");
                ui.ClickText(L.Get("pencil.free"));
                Check(view.FreehandPlacement && view.DodgeActive, "Corridor drawing flyout");
                ui.DownMap(2000, 240); ui.MoveMap(2250, 265); ui.MoveMap(2500, 280);
                ui.MoveMap(2750, 265); ui.UpMap(3000, 240);
                CheckWalls("Freehand", 2000, 3000);
                ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(map), "Undo Freehand corridor");
                view.SetSliderEditingMode(SliderEditingMode.PenTool);

                void CheckWalls(string mode, int head, int tail)
                {
                    var walls = view.Document.Tracks;
                    Check(walls.Count == 2 && view.Document.Fruits.Count > 1, mode + " walls and row " + view.StatusMessage);
                    Check(walls.All(t => t.Nodes[0].TimeMs == head && t.Nodes[^1].TimeMs == tail), mode + " endpoints");
                    for (int time = head; time <= tail; time += 50)
                        Check(Math.Abs(CurveMath.PositionAtTime(walls[1], time) - CurveMath.PositionAtTime(walls[0], time) - 103) < .001,
                            mode + " constant gap");
                    var output = OsuBeatmapWriter.Serialize(view.Document);
                    Check(output.ObjectSequenceMatches && output.ReadBack.ImportedSliders.Count == 2, mode + " simultaneous export");
                }

                ui.ClickText(L.Get("aspire.draw"));
                Check(!view.DodgeActive, "Fill leaves dodge preview");
                Outline();
                var fill = view.Document.Fruits.Skip(1).ToArray();
                Check(fill.Length > 10 && fill.Any(f => Math.Abs(f.TimeMs % 125) > 1)
                    && fill.All(f => f.X is >= 79 and <= 433 && f.TimeMs is >= 1999 and <= 4001), "Free fill ignores beat snap");
                Check(fill.GroupBy(f => f.TimeMs).Select(g => (int)Math.Round(g.Min(f => f.X))).Distinct().Count() == 2,
                    "Triangular rows");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(map), "Undo shape");
                ui.ClickText(L.Get("aspire.triangles")); ui.ClickText(L.Get("aspire.free"));
                var snap = typeof(EditorView).GetField("snap", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                snap.SetValue(view, false);
                Outline();
                fill = view.Document.Fruits.Skip(1).ToArray();
                Check(fill.Select(f => f.TimeMs).Distinct().Count() >= 15 && fill.All(f => f.TimeMs % 125 == 0 && f.X % 4 == 0)
                    && fill.GroupBy(f => f.TimeMs).Select(g => g.Min(f => f.X)).Distinct().Count() == 1, "Snapped square grid");
                ui.Key('Z', ctrl: true);
                snap.SetValue(view, true);

                view.RequestMediaFile = (_, answer) => answer("mask.png");
                view.DecodePaletteImage = _ => new(2, 2, [255,255,255,255, 0,0,0,0, 0,0,0,0, 0,0,0,0]);
                ui.Paint(); ui.ClickText(L.Get("aspire.image"));
                for (int i = 0; i < 500 && !view.MaskEditorVisible; i++)
                { Thread.Sleep(2); ui.Paint(); }
                Check(view.MaskEditorVisible && view.Document.ContentEquals(map), "Confirm mask before placing");
                ui.Key(13);
                ui.DownMap(2000, 80); ui.UpMap(4000, 432);
                Check(view.Document.Fruits.Count > 1 && view.Document.Fruits.Skip(1).All(f => f.X <= 256.01 && f.TimeMs >= 3000),
                    "Image alpha and orientation " + view.StatusMessage);
                ui.ClickText(L.Get("aspire.editMask"));
                ui.ClickText(L.Get("aspire.invert")); ui.Key(13);
                Check(view.Document.Fruits.Skip(1).Any(f => f.X > 256 && f.TimeMs < 3000), "Invert placed mask");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(map), "Undo mask edit and placement");
                var box = view.BpmMultiplierBounds;
                ui.Click(box.X + 10, box.Y + 10); ui.ClickText("4×");
                Check(view.Document.EnableSliderBpmMultiplier && view.Document.DefaultSliderBpmMultiplier == 4, "Canvas BPM edit");
                ui.ClickText(L.Get("aspire.dtb")); ui.Key('B'); ui.ClickMap(2500, 256); ui.ClickMap(3000, 256); ui.Key(13);
                Check(view.Document.Tracks.Count == 2 && view.Document.Tracks.All(t => t.BpmMultiplier == 4), "Walls use BPM " + view.StatusMessage);
                var timed = view.Document.DeepClone();
                ui.ClickText(L.Get("aspire.mode"));
                Check(!view.AspireActive && !view.DodgeActive && view.Document.ContentEquals(timed)
                    && OsuBeatmapWriter.Serialize(view.Document).ReadBack.TimingPoints.Any(t => t.Uninherited && t.TimeMs == 2500 && t.BeatLengthMs == 125),
                    "Leaving Aspire keeps exported red timing");

                void Outline()
                {
                    ui.DownMap(2000, 80); ui.MoveMap(4000, 80);
                    ui.MoveMap(4000, 432); ui.UpMap(2000, 432);
                }
                void Adjust(string key, int value, bool increase)
                {
                    var label = ui.Canvas.Texts.Single(t => t.Value == L.Get(key, value));
                    ui.Click(view.MappingCanvasSelectorBounds.X + (increase ? 86 : 10), label.Y + 5);
                }
            }
        }
        finally { L.SetLanguage(language); }
    }

    private static void CheckEditableFills()
    {
        var ui = new Ui(false);
        var view = ui.View;
        view.LibrarySettings.ExperimentalAspireMapping = true;
        var map = new MapDocument { DurationMs = 10000, BeatLengthMs = 500 };
        map.Fruits.Add(new() { TimeMs = 3000, X = 245 });
        ui.LoadDocument(map.DeepClone());
        ui.ClickText(L.Get("aspire.mode"));
        ui.ClickText(L.Get("aspire.draw"));
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.fillInspector"))
            && ui.Canvas.Texts.Count(t => t.Value == L.Get("aspire.triangles")) == 1
            && !ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.pitch", 32)), "Draw immediately shows only the inspector settings");
        void AdjustStep(string sign, bool fine = false)
        {
            var label = ui.Canvas.Texts.Single(t => t.Value == L.Get("dtb.step"));
            var button = ui.Canvas.Texts.Where(t => t.Value == sign && t.X > label.X && t.X < label.X + 200)
                .MinBy(t => Math.Abs(t.Y - label.Y))!;
            view.SetModifiers(false, fine);
            ui.Click(button.X + 3, button.Y + 4);
            view.SetModifiers(false, false);
        }
        AdjustStep("+"); AdjustStep("−", true);
        Check(ui.Canvas.Texts.Any(t => t.Value == "39") && view.Document.ContentEquals(map), "Step uses eight pixels or one with Shift");
        AdjustStep("−"); AdjustStep("+", true);
        Outline(2000, 4000, 80, 432);
        ui.ClickMap(3140, 200);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("dtb.break")), "Single click in Draw selects a shape");
        var full = view.Document.DeepClone();
        AdjustStep("+", true);
        Check(view.Document.Fruits.Skip(1).All(f => f.Dtb?.Step == 33), "Fine step on placed shape");
        ui.Key('Z', ctrl: true);
        ui.ClickMap(3140, 200);
        Check(full.DtbGrids.Single().Fill?.Contours.Single().Vertices.Count == 4
            && view.SelectedObjectIds.Count == full.Fruits.Count - 1, "Select a freehand fill");
        ui.ClickText(L.Get("aspire.draw"));
        Outline(1120, 1720, 95, 220);
        Outline(1240, 1900, 280, 410);
        var joined = view.Document.DeepClone();
        var drawing = joined.DtbGrids.Single();
        Check(drawing.Fill!.Contours.Count == 3 && drawing.Group == full.DtbGrids.Single().Group
            && joined.Fruits.Any(f => f.TimeMs < 1900 && f.X < 230)
            && joined.Fruits.Any(f => f.TimeMs < 1900 && f.X > 260)
            && full.Fruits.All(f => joined.Fruits.Any(g => g.Id == f.Id && g.TimeMs == f.TimeMs && g.X == f.X))
            && joined.Fruits.Skip(1).All(f => f.Dtb?.Group == drawing.Group)
            && view.SelectedObjectIds.Count == joined.Fruits.Count - 1, "Draw adds disconnected outlines on the same lattice");
        ui.ClickMap(1410, 350);
        ui.DownMap(3000, 80); ui.MoveMap(3000, 130); ui.UpMap(3000, 130);
        Check(view.Document.DtbGrids.Single().Fill!.Contours[0].Vertices[0].Control is not null,
            "Selecting a new outline exposes the first outline's handles");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(joined), "Undo an edit on the first outline");
        AdjustStep("+");
        Check(view.Document.Fruits.Skip(1).All(f => f.Dtb?.Step == 40)
            && view.Document.Fruits.Any(f => f.TimeMs < 1850) && view.Document.Fruits.Any(f => f.TimeMs > 2100),
            "One step setting resamples all outlines");
        ui.Key('Z', ctrl: true);
        ui.ClickMap(3140, 200);
        ui.ClickText(L.Get("dtb.break"));
        Check(view.Document.DtbGrids.Count == 0 && view.Document.Fruits.All(f => f.Dtb is null),
            "Break apart releases the whole drawing");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(joined), "Undo break restores the drawing");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(full), "Undo one stroke at a time");
        ui.ClickMap(3140, 200);
        ui.ClickText(L.Get("aspire.erase"));
        Outline(2450, 3550, 185, 330);
        var hole = view.Document.DeepClone();
        Check(hole.Fruits.Count < full.Fruits.Count && hole.Fruits.Any(f => f.Id == map.Fruits[0].Id)
            && hole.Fruits.All(f => f.Dtb is null || f.X < 185 || f.X >= 330 || f.TimeMs < 2450 || f.TimeMs >= 3550),
            "Erase fill cells while preserving manual notes");
        ui.MoveMap(3500, 140);
        Check(view.UsesCanvasCursor, "Erase cursor stays active");
        Outline(2600, 3100, 100, 160);
        Check(view.Document.DtbGrids.Single().Fill!.Contours.Count == 3
            && view.Document.DtbGrids.Single().Fill!.Contours[^1].Subtract && view.Document.Fruits.Count < hole.Fruits.Count,
            "Second erase stroke stays on the same shape");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(hole), "Undo only the second erase stroke");
        ui.ClickText(L.Get("aspire.fill"));
        Outline(2700, 3300, 215, 300);
        Check(view.Document.Fruits.Count > hole.Fruits.Count && view.Document.Fruits.Count < full.Fruits.Count
            && hole.Fruits.All(f => view.Document.Fruits.Any(g => g.Id == f.Id && g.X == f.X && g.TimeMs == f.TimeMs)),
            "Add within a hole without shifting existing cells");
        var restored = view.Document.DeepClone();
        ui.MoveMap(3500, 180);
        Check(view.UsesCanvasCursor, "Fill remains active with a brush cursor");
        Outline(2080, 2340, 140, 240);
        Check(view.Document.DtbGrids.Single().Fill!.Contours.Count == 4, "Fill can be repeated");
        ui.Key('1');
        Check(!view.UsesCanvasCursor, "Select returns to normal cursor");
        ui.Key('Z', ctrl: true);
        ui.ClickMap(3000, 120);
        RightClick(3000, 252);
        Check(view.Document.DtbGrids.Single().Fill!.Contours.Count == 2
            && view.Document.Fruits.Count == hole.Fruits.Count, "Right click removes only the top fill");
        RightClick(3000, 252);
        Check(view.Document.DtbGrids.Single().Fill!.Contours.Count == 1
            && view.Document.Fruits.Count == full.Fruits.Count, "Right click inside a hole removes the erase layer");
        RightClick(3000, 252);
        Check(view.Document.ContentEquals(map), "Right click removes the remaining shape");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(restored), "Undo layer deletions");
        ui.ClickMap(3000, 120);
        ui.DownMap(3000, 80); ui.MoveMap(3000, 160); ui.UpMap(3000, 160);
        var curved = view.Document.DeepClone();
        Check(curved.DtbGrids.Single().Fill!.Contours[0].Vertices[0].Control is not null
            && curved.Fruits.Count < restored.Fruits.Count, "Drag edge midpoint to bend an existing outline");
        ui.ClickMap(3000, 160, ctrl: true);
        var split = view.Document.DeepClone();
        var vertices = split.DtbGrids.Single().Fill!.Contours[0].Vertices;
        Check(vertices.Count == 5 && vertices[0].Control is not null && vertices[1].Control is not null
            && Math.Abs(vertices[1].Point.X - 160) < .1 && split.Fruits.Select(f => f.Id).SequenceEqual(curved.Fruits.Select(f => f.Id)),
            "Ctrl click splits the curved outline without resampling");
        RightClick(3000, 160);
        Check(view.Document.DtbGrids.Single().Fill!.Contours[0].Vertices.Count == 4
            && view.Document.Fruits.Count == curved.Fruits.Count, "Right click removes only the anchor");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(split), "Undo anchor removal");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(curved), "Undo anchor insertion");
        if (view.SelectedObjectIds.Count == 0) ui.ClickMap(3000, 380);
        ui.DownMap(4000, 432); ui.MoveMap(3750, 370); ui.Key(27);
        Check(view.Document.ContentEquals(curved), "Cancel outline point drag");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(restored), "Undo curved edge");
        Check(ProjectSerializer.Read(ProjectSerializer.Serialize(curved)).ContentEquals(curved), "Persist editable outlines");

        ui.ClickMap(3000, 120);
        Check(view.CopySelection() && view.PasteSelection(), "Copy and paste an editable layered fill");
        ui.Paint();
        var pastedFill = view.Document.DtbGrids.Last().Fill!;
        Check(pastedFill.Layer > restored.DtbGrids.Single().Fill!.Contours.Max(c => c.Layer)
            && pastedFill.Contours.Select(c => c.Layer).SequenceEqual(pastedFill.Contours.Select(c => c.Layer).Order()),
            "Pasted layers stay together above existing erase strokes");
        var legacy = view.Document.DeepClone();
        Check(view.SelectedObjectIds.Count == legacy.Fruits.Count - 1,
            "Several stored Draw groups share one selection");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(restored), "Undo layered paste");
        ui.ClickText(L.Get("aspire.draw"));
        Outline(2750, 3780, 110, 370);
        var overlapping = view.Document.DeepClone();
        Check(overlapping.DtbGrids.Single().Fill!.Contours.Count == restored.DtbGrids.Single().Fill!.Contours.Count + 1
            && overlapping.DtbGrids.Single().Group == restored.DtbGrids.Single().Group,
            "Reopening Draw appends an overlapping outline to the existing fill");
        ui.ClickMap(3050, 142);
        Check(view.SelectedObjectIds.Count == overlapping.Fruits.Count - 1 && !view.UsesCanvasCursor,
            "Click selects the whole drawing and reveals its handles");
        ui.ClickText(L.Get("aspire.erase"));
        Outline(2890, 3450, 115, 355);
        var erased = view.Document.DeepClone();
        bool Inside(Fruit f) => f.TimeMs is > 2891 and < 3449 && f.X is > 116 and < 354;
        Check(erased.DtbGrids.All(g => g.Hidden.Any(Inside)) && erased.Fruits.Where(Inside).Single().Id == map.Fruits[0].Id
            && ProjectSerializer.Read(ProjectSerializer.Serialize(erased)).ContentEquals(erased),
            "An erase across both layers keeps manual fruit and persists hidden cells");
        RightClick(3100, 160);
        Check(view.Document.Fruits.Select(f => f.Id).ToHashSet().SetEquals(overlapping.Fruits.Select(f => f.Id)),
            "Deleting the erase restores both layers without filling older holes");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        RightClick(3050, 142);
        Check(view.Document.ContentEquals(restored), "Right click removes only the top outline");
        ui.ClickText(L.Get("aspire.draw"));
        Outline(2850, 3700, 110, 375);
        RightClick(3050, 142);
        Check(view.Document.ContentEquals(restored), "Right click in Draw deletes the last shape without a selection click");

        ui.LoadDocument(ProjectSerializer.Read(ProjectSerializer.Serialize(legacy)));
        if (!view.AspireActive) ui.ClickText(L.Get("aspire.mode"));
        ui.ClickText(L.Get("aspire.draw"));
        Check(view.Document.ContentEquals(legacy) && view.SelectedObjectIds.Count == legacy.Fruits.Count - 1,
            "Opening Draw on existing fills preserves their samples");
        ui.Key('1');
        var old = legacy.DtbGrids.Last().Fill!.Contours[0].Vertices[1].Point;
        ui.DownMap(old.TimeMs, old.X); ui.MoveMap(old.TimeMs + 110, old.X + 40); ui.UpMap(old.TimeMs + 110, old.X + 40);
        Check(view.Document.DtbGrids.Last().Fill!.Contours[0].Vertices[1].Point != old,
            $"Edit a second saved group's anchor without switching objects {old} {ui.ScreenAt(old.TimeMs, old.X)} {view.StatusMessage}");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(legacy), "Undo edits across stored groups");
        AdjustStep("+");
        Check(view.Document.DtbGrids.Single().Fill!.Contours.Count == 6
            && view.Document.Fruits.Skip(1).All(f => f.Dtb?.Step == 40),
            "Changing shared settings combines legacy outlines");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(legacy), "Undo shared settings restores each original grid");

        var distant = full.DeepClone();
        distant.DurationMs = 1205000;
        var distantFrame = distant.DtbGrids.Single();
        distantFrame.TransformFrom(distantFrame, t => t + 1200000, x => x);
        foreach (var f in distant.Fruits.Where(f => f.Dtb is not null)) f.TimeMs += 1200000;
        ui.LoadDocument(distant.DeepClone());
        if (!view.AspireActive) ui.ClickText(L.Get("aspire.mode"));
        ui.ClickText(L.Get("aspire.draw"));
        Outline(1500, 3000, 110, 350);
        Check(view.Document.DtbGrids.Single().Fill!.Contours.Count == 2
            && view.Document.Fruits.Count > distant.Fruits.Count
            && distant.Fruits.All(f => view.Document.Fruits.Any(g => g.Id == f.Id && g.TimeMs == f.TimeMs && g.X == f.X)),
            "Distant contours keep the original cell positions without sampling the empty interval");

        string folder = Path.GetFullPath(Path.Combine(OperatingSystem.IsMacOS() ? "/private/tmp" : "artifacts/tests/aspire", "mask-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "mask.catchdiff");
        string original = Path.Combine(folder, "original-mask.png");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "assets", "branding", "mark.png"), original);
        ui.LoadDocument(map.DeepClone());
        if (!view.AspireActive) ui.ClickText(L.Get("aspire.mode"));
        view.RequestMediaFile = (_, answer) => answer(original);
        view.DecodePaletteImage = file =>
        {
            if (!File.Exists(file)) return null;
            var data = new byte[64 * 64 * 4];
            for (int i = 0; i < data.Length; i += 4)
            {
                data[i + 3] = 255;
                data[i] = data[i + 1] = data[i + 2] = (byte)(i / 4 % 64 < 32 ? 50 : 210);
            }
            return new(64, 64, data);
        };
        ui.Paint(); ui.ClickText(L.Get("aspire.image"));
        for (int i = 0; i < 500 && !view.MaskEditorVisible; i++) { Thread.Sleep(2); ui.Paint(); }
        Check(view.MaskEditorVisible, "Import opens the mask editor");
        ui.ClickText(L.Get("aspire.silhouette"));
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.maskHint")), "Composed silhouette legend");
        ui.ClickText(L.Get("aspire.light"));
        ui.ClickText(L.Get("aspire.original"));
        Brush(.25f, .1f, .9f);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.added")), "Painting over the original returns to the overlay");
        ui.Key('Z', ctrl: true); ui.Key('Y', ctrl: true);
        Check(view.Document.ContentEquals(map), "Brush history is private to the mask");
        ui.Key(13);
        ui.DownMap(2000, 80); ui.MoveMap(3400, 320); ui.Key(27);
        Check(view.Document.ContentEquals(map), "Canceling image placement keeps the mask ready to place");
        ui.DownMap(2000, 80); ui.UpMap(4000, 432);
        var placed = view.Document.DeepClone();
        var saved = placed.DtbGrids.Single().Fill!.Mask!;
        Check(saved.Channel == MaskChannel.Light && saved.Contains(.25, .5) && !saved.Contains(.1, .5)
            && saved.Contains(.9, .5), "Select a channel and paint a continuous stroke");
        Check(view.ActiveTool == "Select" && view.StatusMessage == L.Get("aspire.imagePlaced", view.SelectedObjectIds.Count)
            && ui.Canvas.Texts.Any(t => t.Value == L.Get("aspire.editMask"))
            && view.SelectedObjectIds.ToHashSet().SetEquals(placed.Fruits.Where(f => f.Dtb is not null).Select(f => f.Id)),
            "Releasing the image selects only the placed fill and opens its inspector");
        ui.ClickText(L.Get("aspire.draw"));
        Outline(1100, 1700, 80, 260); Outline(1200, 1800, 300, 430);
        Check(view.Document.DtbGrids.Count == 2 && view.Document.DtbGrids.Last().Fill!.Contours.Count == 2
            && placed.Fruits.All(f => !view.SelectedObjectIds.Contains(f.Id)),
            "The shared Draw selection excludes images and independent notes");
        ui.Key('1'); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(placed), "Undo both strokes beside an image");
        ProjectSerializer.WriteFile(placed, path);
        Check(!File.ReadAllText(path).Contains("original-mask.png", StringComparison.OrdinalIgnoreCase), "No source filename");
        File.Delete(original);
        view.DecodePaletteImage = null; view.RequestMediaFile = null;
        ui.LoadDocument(ProjectSerializer.ReadFile(path));
        Check(view.Document.ContentEquals(placed), "Reload embedded mask without image");
        ui.Key('1');
        var fruit = view.Document.Fruits.Last(f => f.Dtb is not null);
        ui.ClickMap(fruit.TimeMs, fruit.X);
        ui.ClickText(L.Get("aspire.editMask"));
        ui.ClickText(L.Get("aspire.erase")); Brush(.75f, .1f, .9f);
        ui.Key(27);
        Check(view.Document.ContentEquals(placed) && !view.MaskEditorVisible, "Cancel mask preserves original pixels");
        ui.ClickText(L.Get("aspire.editMask"));
        ui.ClickText(L.Get("aspire.dark")); Brush(.25f, .1f, .9f, 2);
        ui.Key(13);
        var changed = view.Document.DeepClone();
        var mask = changed.DtbGrids.Single().Fill!.Mask!;
        Check(!view.MaskEditorVisible && mask.Contains(.1, .5) && !mask.Contains(.25, .5) && !mask.Contains(.9, .5)
            && changed.Fruits.All(f => f.Dtb is null || f.X <= 256.01) && saved.Contains(.25, .5),
            "Reapply an edited mask to placed fruits");
        ProjectSerializer.WriteFile(changed, path);
        Check(ProjectSerializer.ReadFile(path).ContentEquals(changed) &&
            ProjectSerializer.ReadProject(ProjectSerializer.Serialize(BeatmapProject.FromDocuments([changed])))
                .Difficulties.Single().Document.ContentEquals(changed), "Persist new mask in both project formats");
        var end = changed.DtbGrids.Single().End;
        ui.DownMap(end.TimeMs, end.X); ui.MoveMap(end.TimeMs + 250, end.X + 24); ui.UpMap(end.TimeMs + 250, end.X + 24);
        Check(view.Document.DtbGrids.Single().End.TimeMs > end.TimeMs + 200
            && view.Document.DtbGrids.Single().Fill!.Mask == mask, "Resize image without changing mask");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(changed), "Undo image size");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(placed), "Undo mask as a single edit");
        File.Delete(path);
        Directory.Delete(folder);

        void Outline(double t0, double t1, double x0, double x1)
        {
            ui.DownMap(t0, x0); ui.MoveMap(t1, x0); ui.MoveMap(t1, x1); ui.UpMap(t0, x1);
        }
        void RightClick(double time, double x)
        {
            var p = ui.ScreenAt(time, x);
            view.PointerDown(p.X, p.Y, 2, false, false); view.PointerUp(p.X, p.Y, 2); ui.Paint();
        }
        void Brush(float u, float v1, float v2, int button = 0)
        {
            var r = view.MaskPreviewBounds;
            float x = r.X + u * r.Width;
            view.PointerDown(x, r.Y + v1 * r.Height, button, false, false);
            view.PointerMove(x, r.Y + v2 * r.Height, false, false);
            view.PointerUp(x, r.Y + v2 * r.Height, button); ui.Paint();
        }
    }

    private sealed class DragClock : TimeProvider
    {
        private long now;
        public override long GetTimestamp() => now;
        public void Advance() => now += TimestampFrequency / 30;
    }

    private static void CheckElements()
    {
        var clock = new DragClock();
        var ui = new Ui(false, clock);
        var view = ui.View;
        view.LibrarySettings.ExperimentalAspireMapping = true;
        var map = new MapDocument { DurationMs = 10000, CircleSize = 5, BeatLengthMs = 500 };
        map.Fruits.Add(new() { TimeMs = 1500, X = 130 });
        ui.LoadDocument(map);
        ui.ClickText(L.Get("aspire.mode"));
        ui.ClickText(L.Get("aspire.dtb"));
        ui.ClickMap(1000, 256);
        Check(view.Document.Fruits.Skip(1).All(f => f.Dtb is { Gap: 128, Step: 64 } && Math.Abs(f.X / 16 - Math.Round(f.X / 16)) < .001),
            "Default dimensions align to Medium");
        ui.Key('1'); ui.ClickMap(1000, 192);
        Check(view.SelectedObjectIds.Count == 8, "Select entire row " + view.StatusMessage);
        SetDimension("dtb.step", 32);
        Check(view.SelectedObjectIds.Count == 14 && view.Document.Fruits.Count == 15, "Change row pitch");
        SetDimension("dtb.gap", 192);
        Check(view.Document.Fruits.Skip(1).All(f => Math.Abs(f.X - 256) >= 95.99), "Resize gap");
        var edited = view.Document.DeepClone();
        ui.ClickText(L.Get("dtb.break"));
        Check(view.Document.Fruits.All(f => f.Dtb is null), "Break row");
        ui.ClickMap(1000, 160);
        Check(view.SelectedObjectIds.Count == 1, "Individual fruit after break");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(edited), "Undo break");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(map), "Undo element creation");
        foreach (var (key, side) in new[] { ("dtb.neither", DtbSides.None), ("dtb.left", DtbSides.Left),
            ("dtb.right", DtbSides.Right), ("dtb.both", DtbSides.Both) })
        {
            Mode(2, key);
            var mode = view.SliderMode;
            if (side == DtbSides.None) view.SetSliderEditingMode(SliderEditingMode.OsuLegacy);
            ui.ClickMap(1000, 256); ui.ClickMap(2000, 256); ui.Key(13);
            var group = view.Document.Tracks;
            Check(group.Count == 2 && group.All(t => t.Dtb?.Sides == side), key + " walls " + view.StatusMessage);
            var fruits = view.Document.Fruits.Where(f => f.Dtb is not null).ToArray();
            Check(fruits.Length == (side == DtbSides.None ? 0 : side == DtbSides.Both ? 54 : 27)
                && fruits.All(f => f.TimeMs % 125 == 0 && (f.X < 192 && side.HasFlag(DtbSides.Left)
                    || f.X > 320 && side.HasFlag(DtbSides.Right))), key + " subdivisions " + fruits.Length);
            Check(OsuBeatmapWriter.Serialize(view.Document).ObjectSequenceMatches, "Corridor output");
            if (side == DtbSides.None)
            {
                var straight = view.Document.DeepClone();
                ui.Key('1'); ui.ClickMap(1500, 256);
                ui.ClickMap(1500, 256, ctrl: true);
                Check(view.Document.Tracks.All(t => t.Nodes.Count == 3 && t.Nodes[1].TimeMs == 1500),
                    "Ctrl-click promotes a straight midpoint to a boundary");
                var mid = ui.ScreenAt(1500, 256);
                view.PointerDoubleClick(mid.X, mid.Y, false, false); ui.Paint();
                Check(view.Document.Tracks.All(t => SliderControlEditing.Vertices(t) is [_, { Type: null }, _]),
                    "Double-click merges the segments");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                ui.ClickMap(1500, 256); ui.ClickMap(1500, 130, ctrl: true);
                Check(view.SelectedObjectIds.Count == 3 && view.Document.ContentEquals(straight),
                    "Ctrl-click on an unrelated fruit extends the selection");
                view.SetSliderEditingMode(mode);
            }
            if (side == DtbSides.Both)
            {
                var copy = ProjectSerializer.Read(ProjectSerializer.Serialize(view.Document));
                Check(view.Document.ContentEquals(copy), "DTB project round trip");
                var project = BeatmapProject.FromDocuments([copy]);
                Check(ProjectSerializer.ReadProject(ProjectSerializer.Serialize(project)).Difficulties[0].Document.ContentEquals(copy),
                    "Multi-difficulty DTB round trip");
                ui.Key('1'); ui.ClickMap(1500, 384);
                Check(view.SelectedObjectIds.Count == 56, "Select from side fruit");
                int initialCount = SliderControlEditing.Vertices(copy.Tracks[0]).Count;
                bool HasControl(CurveTrack wall) => SliderControlEditing.Vertices(wall).Any(v => v.Type is null
                    && Math.Abs(v.Point.TimeMs - 1500) < .1 && Math.Abs(v.Point.X - wall.Dtb!.OffsetX - 288) < .1);
                ui.ClickMap(1500, 288, ctrl: true);
                var curved = view.Document.DeepClone();
                Check(curved.Tracks.Count == 2 && curved.Tracks.All(t => HasControl(t)
                    && SliderControlEditing.Vertices(t).Count == initialCount + 1), "Ctrl-click inserts a control on both walls " + view.StatusMessage);
                ui.ClickMap(1500, 288, ctrl: true);
                var corner = view.Document.DeepClone();
                Check(corner.Tracks.Count == 2 && corner.Tracks.All(t => t.Nodes.Count == 3
                    && Math.Abs(t.Nodes[1].X - t.Dtb!.OffsetX - 288) < .1 && Math.Abs(t.Nodes[1].TimeMs - 1500) < .1)
                    && corner.Fruits.Any(f => f.TimeMs == 1500 && Math.Abs(f.X - 416) < .1)
                    && corner.Fruits.Any(f => f.TimeMs == 1500 && Math.Abs(f.X - 160) < .1)
                    && OsuBeatmapWriter.Serialize(corner).ObjectSequenceMatches, "Red point splits both walls and updates fills");
                var point = ui.ScreenAt(1500, 288);
                void RightClickPoint()
                {
                    view.PointerDown(point.X, point.Y, 2, false, false);
                    view.PointerUp(point.X, point.Y, 2); ui.Paint();
                }
                RightClickPoint();
                Check(view.Document.Tracks.All(HasControl),
                    "Right-click restores a curved corridor control");
                RightClickPoint();
                Check(view.Document.Tracks.Count == 2 && view.Document.Tracks.All(t => !HasControl(t)
                    && SliderControlEditing.Vertices(t).Count == initialCount),
                    "Right-click removes the control and keeps the corridor");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(corner), "Undo corridor control removal and restore");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(curved), "Undo red point");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(copy), "Undo corridor insertion");
                ui.ClickMap(1500, 384);
                ui.DownMap(2000, 256); ui.MoveMap(2000, 320); ui.UpMap(2000, 320);
                Check(view.Document.Tracks.All(t => Math.Abs(t.Nodes[^1].X - t.Dtb!.OffsetX - 320) < .1)
                    && view.Document.Fruits.Any(f => f.TimeMs == 2000 && f.X == 192)
                    && view.Document.Fruits.All(f => f.TimeMs != 2000 || f.X != 384), "Corridor endpoint regenerates both fills");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(copy), "Undo corridor endpoint");
                ui.ClickMap(1500, 384);
                ui.ClickText(L.Get("dtb.both"));
                Check(view.Document.Tracks.Count == 2 && view.Document.Fruits.Count == 1, "Hollow both sides after placement");
                SetDimension("dtb.gap", 160);
                Check(Math.Abs(view.Document.Tracks[0].Nodes[0].X - 176) < .01, "Resize corridor");
                ui.ClickText(L.Get("dtb.break"));
                Check(view.Document.Tracks.Count == 2 && view.Document.Tracks.All(t => t.Dtb == null), "Break corridor");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(copy), "Undo inspector");
            }
            ui.Key('Z', ctrl: true);
            Check(view.Document.ContentEquals(map), "Whole corridor undo");
        }

        Mode(3, "dtb.rect");
        ui.DownMap(1000, 20); ui.MoveMap(2000, 490); ui.UpMap(2000, 490);
        var grid = view.Document.DeepClone();
        Check(grid.Fruits.Count == 64 && grid.Fruits.Skip(1).All(f => f.Dtb?.Kind == DtbKind.Grid),
            "Grid rows and columns " + grid.Fruits.Count);
        ui.ClickMap(1500, 200);
        Check(view.SelectedObjectIds.Count == 63 && view.Document.ContentEquals(grid), "Select a frame in Fill rect");
        SetDimension("dtb.step", 32);
        Check(view.Document.Fruits.Count == 136 && grid.Fruits.All(f => view.Document.Fruits.Any(g => g.Id == f.Id)),
            "Grid inspector fills new columns while retaining existing cells");
        SetDimension("dtb.gap", 96);
        Mode(3, "dtb.carve");
        ui.ClickMap(1000, 128); ui.ClickMap(2000, 128); ui.Key(13);
        Check(view.Document.DtbGrids.Single().Cuts.Single().Gap == 96, "New paths use this grid's gap");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(grid), "Undo grid parameters and cut");
        Mode(3, "dtb.rect");
        var frameBefore = grid.DtbGrids.Single();
        var resizePoint = ui.ScreenAt(frameBefore.End.TimeMs, frameBefore.End.X);
        ui.MoveMap(frameBefore.End.TimeMs, frameBefore.End.X);
        Check(view.DiagonalResizeCursor != 0, "Fill rect shows the resize cursor");
        ui.DownMap(frameBefore.End.TimeMs, frameBefore.End.X);
        var seekStart = view.PlayheadMs;
        view.Wheel(resizePoint.X, resizePoint.Y, -120, false); ui.Paint();
        Check(view.PlayheadMs > seekStart, "Wheel during corner resize");
        var wheelTime = view.PlayheadMs;
        ui.Key(39);
        Check(view.PlayheadMs > wheelTime, "Step forward during corner resize");
        view.PointerUp(resizePoint.X, resizePoint.Y, 0); ui.Paint();
        var taller = view.Document.DtbGrids.Single();
        Check(taller.Start == frameBefore.Start && taller.End.TimeMs > frameBefore.End.TimeMs + 200,
            "Stationary corner follows time with the opposite corner fixed");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(grid), "Single undo after navigating during resize");
        ui.DownMap(1500, 240);
        var edgeTime = view.PlayheadMs;
        view.PointerMove(resizePoint.X, view.CanvasPlotBounds.Y + 1, false, false);
        clock.Advance(); ui.Paint();
        Check(view.MarqueeScrollNeedsRedraw && view.PlayheadMs > edgeTime, "Fill rect scrolls forward at top");
        edgeTime = view.PlayheadMs;
        view.PointerMove(resizePoint.X, view.CanvasPlotBounds.Bottom - 1, false, false);
        clock.Advance(); ui.Paint();
        Check(view.PlayheadMs < edgeTime, "Fill rect scrolls backward at bottom");
        ui.Key(27);
        Check(!view.MarqueeScrollNeedsRedraw && view.Document.ContentEquals(grid), "Cancel scrolling rectangle");
        Mode(3, "dtb.carve");
        ui.ClickMap(1000, 128); ui.ClickMap(1500, 160); ui.ClickMap(2000, 128); ui.Key(13);
        var carved = view.Document.DeepClone();
        Check(carved.Tracks.Count == 0 && carved.Fruits.Count < grid.Fruits.Count &&
            carved.Fruits.All(f => f.Dtb is null || f.TimeMs != 1500 || f.X != 192), "Curved cut " + view.StatusMessage);
        Check(carved.DtbGrids.Single().Cuts.Count == 1, "Cut path persists");
        ui.ClickMap(875, 64); ui.ClickMap(2125, 320); ui.Key(13);
        var crossed = view.Document.DeepClone();
        Check(crossed.DtbGrids.Single().Cuts.Count == 2, "Second path spans the frame");
        CheckExperimentalSetting(crossed);
        Check(ProjectSerializer.Read(ProjectSerializer.Serialize(crossed)).ContentEquals(crossed)
            && ProjectSerializer.ReadProject(ProjectSerializer.Serialize(BeatmapProject.FromDocuments([crossed])))
                .Difficulties.Single().Document.ContentEquals(crossed), "Grid and hidden fruits round trip");
        ui.Key('1');
        ui.ClickMap(1500, 160);
        Check(view.SelectedObjectIds.Count == 0 && ui.Canvas.Texts.Any(t => t.Value == "1 / 2")
            && view.Document.ContentEquals(crossed), "Independently select a path");
        var indexLabel = ui.Canvas.Texts.Single(t => t.Value == "1 / 2");
        void CyclePath(string arrow)
        {
            var button = ui.Canvas.Texts.Where(t => t.Value == arrow).OrderBy(t => Math.Abs(t.Y - indexLabel.Y)).First();
            ui.Click(button.X + 2, button.Y + 4);
        }
        CyclePath("›");
        Check(ui.Canvas.Texts.Any(t => t.Value == "2 / 2"), "Cycle overlapping paths");
        CyclePath("‹");
        SetDimension("dtb.gap", 32);
        Check(view.Document.DtbGrids.Single().Cuts.Select(c => c.Gap).SequenceEqual([32d, 128d])
            && view.Document.Fruits.Any(f => f.X == 128 && f.TimeMs == 1500)
            && view.Document.Fruits.All(f => f.TimeMs != 1500 || f.X != 192), "Narrow one path and preserve intersection");
        var narrow = view.Document.DeepClone();
        ui.ClickText(L.Get("dtb.selectGrid"));
        SetDimension("dtb.step", 32);
        var denser = view.Document.DtbGrids.Single();
        Check(denser.Cuts.Select(c => c.Gap).SequenceEqual([32d, 128d]) &&
            denser.Cuts.Zip(narrow.DtbGrids.Single().Cuts).All(pair => pair.First.Path.Id == pair.Second.Path.Id)
            && denser.Hidden.Count + view.Document.Fruits.Count == 136, "Grid step preserves path widths and identities");
        SetDimension("dtb.gap", 160);
        Check(view.Document.DtbGrids.Single().Cuts.All(c => c.Gap == 160)
            && view.Document.Fruits.All(f => f.Id == map.Fruits[0].Id || f.TimeMs != 1500 || f.X is < 96 or > 256),
            "Grid gap reapplies the union of all paths");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(narrow), "Undo grid changes with crossing cuts");
        ui.ClickMap(1500, 160);
        SetDimension("dtb.gap", 240);
        Check(view.Document.Fruits.All(f => f.X != 256 || f.TimeMs != 1500), "Widen current path");
        ui.ClickText(L.Get("dtb.deletePath"));
        Check(view.Document.DtbGrids.Single().Cuts.Single().Path.Id == crossed.DtbGrids.Single().Cuts[1].Path.Id
            && view.Document.Fruits.Any(f => f.X == 128 && f.TimeMs == 1500)
            && view.Document.Fruits.All(f => f.TimeMs != 1500 || f.X != 192)
            && view.Document.Fruits.Any(f => f.Id == map.Fruits[0].Id), "Delete one path and restore only free cells");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(crossed), "Undo path deletion and widths");
        ui.ClickMap(1750, CurveMath.PositionAtTime(crossed.DtbGrids.Single().Cuts[1].Path, 1750));
        ui.Key(46);
        Check(view.Document.DtbGrids.Single().Cuts.Single().Path.Id == carved.DtbGrids.Single().Cuts[0].Path.Id
            && view.Document.Fruits.Select(f => f.Id).ToHashSet().SetEquals(carved.Fruits.Select(f => f.Id)), "Delete key removes only selected path");
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(crossed), "Undo path keyboard deletion");
        CheckPathMovement();
        ui.SetSnapDivisor(2);
        foreach (var (time, x, newTime, newX) in new[] { (2000, 20, 2200, 100), (2000, 490, 2210, 420),
            (1000, 20, 810, 48), (1000, 490, 795, 360) })
        {
            var before = crossed.DtbGrids.Single();
            ui.MoveMap(time, x);
            Check(view.DiagonalResizeCursor != 0, "Grid resize cursor");
            ui.DownMap(time, x); ui.MoveMap(newTime, newX);
            Check(view.Document.ContentEquals(crossed), "Corner preview leaves the project unchanged");
            ui.UpMap(newTime, newX);
            var resized = view.Document.DtbGrids.Single();
            Check(Math.Abs((time == 2000 ? resized.End.TimeMs : resized.Start.TimeMs) - newTime) < .01
                && Math.Abs((x == 20 ? resized.Start.X : resized.End.X) - newX) < .01, "Move a single grid corner");
            Check(resized.Cuts.Select(c => (c.Gap, ProjectSerializer.Serialize(new MapDocument { Tracks = { c.Path } })))
                .SequenceEqual(before.Cuts.Select(c => (c.Gap, ProjectSerializer.Serialize(new MapDocument { Tracks = { c.Path } })))),
                "Resizing preserves every curve and width");
            double extra = time == 2000 ? 2125 : 875;
            Check(resized.Hidden.Any(f => f.TimeMs == extra && f.X == (time == 2000 ? 320 : 64))
                && view.Document.Fruits.Any(f => f.TimeMs == extra && f.X == 256)
                && view.Document.Fruits.Any(f => f.Id == map.Fruits[0].Id), $"Reapply cuts in added rows using original divisor at {time}, {x}");
            Check(view.Document.Fruits.Where(f => f.Dtb is not null).Concat(resized.Hidden)
                .All(f => f.X >= resized.Start.X && f.X <= resized.End.X && f.TimeMs >= resized.Start.TimeMs && f.TimeMs <= resized.End.TimeMs),
                "Trim visible and hidden cells");
            ui.Key('Z', ctrl: true);
            Check(view.Document.ContentEquals(crossed), "Undo corner resize");
        }
        ui.SetSnapDivisor(4);
        ui.DownMap(1000, 20); ui.MoveMap(1110, 162); ui.Key(27); ui.UpMap(1110, 162);
        Check(view.Document.ContentEquals(crossed), "Cancel resize");
        ui.DownMap(1500, 160); ui.MoveMap(1500, 384);
        Check(view.Document.ContentEquals(crossed), "Detached grid edit");
        ui.Key(27); ui.UpMap(1500, 384);
        Check(view.Document.ContentEquals(crossed), "Cancel grid edit");
        ui.DownMap(1500, 160); ui.MoveMap(1500, 384); ui.UpMap(1500, 384);
        var changed = view.Document.DeepClone();
        var cells = changed.DtbGrids.Single();
        Check(Math.Abs(cells.Cuts[0].Path.Nodes[1].X - 384) < .1, "Reposition cut anchor " + view.StatusMessage);
        Check(changed.Fruits.Any(f => f.TimeMs == 1500 && f.X == 128) &&
            changed.Fruits.All(f => f.TimeMs != 1500 || f.X != 192 && f.X != 384)
            && changed.Fruits.Any(f => f.Id == map.Fruits[0].Id), "Restore old hole except crossing and cut new lane");
        Check(changed.Fruits.Concat(cells.Hidden).Select(f => f.Id).ToHashSet().SetEquals(grid.Fruits.Select(f => f.Id))
            && changed.Fruits.Count + cells.Hidden.Count == grid.Fruits.Count, "Exactly one copy of each cell");
        Check(view.SelectedObjectIds.Count == 0, "Cut selection excludes grid fruits");
        ui.ClickText(L.Get("dtb.selectGrid"));
        ui.Key('H', ctrl: true);
        var mirrored = view.Document.DtbGrids.Single();
        Check(mirrored.Start.X == 512 - cells.Start.X && Math.Abs(mirrored.Cuts[0].Path.Nodes[1].X - 128) < .1
            && mirrored.Hidden.Select(f => f.X).SequenceEqual(cells.Hidden.Select(f => 512 - f.X)), "Mirror paths, bounds and hidden cells");
        ui.Key('Z', ctrl: true);
        ui.ClickMap(1750, 448);
        ui.DownMap(1750, 448); ui.MoveMap(1875, 448); ui.UpMap(1875, 448);
        var shifted = view.Document.DtbGrids.Single();
        Check(shifted.Start.TimeMs == 1125 && shifted.Cuts[0].Path.Nodes[1].TimeMs == 1625
            && shifted.Hidden.Select(f => f.TimeMs).SequenceEqual(cells.Hidden.Select(f => f.TimeMs + 125)), "Move paths, bounds and hidden cells");
        ui.Key('Z', ctrl: true);
        ui.ClickMap(1750, 448);
        Check(view.CopySelection(), "Copy editable grid");
        view.UpdateTransport(3000, 10000, true, false, false, null, "fixture.wav");
        Check(view.PasteSelection(), "Paste editable grid " + view.StatusMessage); ui.Paint();
        var pasted = view.Document.DtbGrids.Last();
        Check(pasted.Group != cells.Group && pasted.Start.TimeMs == 3000 && Math.Abs(pasted.Cuts[0].Path.Nodes[1].TimeMs - 3500) < .01
            && pasted.Hidden.All(f => f.Dtb?.Group == pasted.Group && f.TimeMs >= 3000), "Detached shifted paths");
        ui.Key(46);
        Check(view.Document.ContentEquals(changed), "Delete pasted grid");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        view.UpdateTransport(0, 10000, true, false, false, null, "fixture.wav"); ui.Paint();
        ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(crossed), "Undo editable path");
        ui.Key('Y', ctrl: true);
        Check(view.Document.ContentEquals(changed), "Redo editable path");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(carved), "Remove second cut");
        Mode(3, "dtb.brush");
        ui.DownMap(1000, 384); ui.MoveMap(2000, 384); ui.Key(27); ui.UpMap(2000, 384);
        Check(view.Document.ContentEquals(carved), "Cancel brush");
        ui.DownMap(1000, 384); ui.MoveMap(2000, 384); ui.UpMap(2000, 384);
        Check(view.Document.Fruits.Count < carved.Fruits.Count && view.Document.Fruits.All(f => f.X != 384)
            && view.Document.Fruits.Any(f => f.Id == map.Fruits[0].Id), "Second lane keeps unrelated fruit");
        var painted = view.Document.DeepClone();
        ui.Key('1');
        ui.ClickMap(1500, 384);
        ui.Key('C', ctrl: true); ui.Key('V', ctrl: true);
        var brushCopy = view.Document.DtbGrids.Single().Cuts.Last();
        Check(brushCopy.BrushScale == painted.DtbGrids.Single().Cuts[1].BrushScale && brushCopy.BrushScale > 0
            && Math.Abs(brushCopy.Path.Nodes[0].X - 320) < .01, "Copy painted path including the original brush radius");
        ui.DownMap(1500, 320); ui.MoveMap(1500, 256); ui.UpMap(1500, 256);
        Check(view.Document.DtbGrids.Single().Cuts.Last().Path.Nodes.All(n => Math.Abs(n.X - 256) < .01)
            && view.Document.Fruits.All(f => f.X != 256 && f.X != 384), "Translate pasted brush independently");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(painted), "Undo brush translation and paste");
        ui.ClickMap(1500, 384);
        SetDimension("dtb.gap", 180);
        Check(view.Document.DtbGrids.Single().Cuts[1].Gap == 180
            && view.Document.Fruits.All(f => f.TimeMs != 1500 || f.X != 320), "Edit brush width from the stroke");
        ui.Key(46);
        Check(view.Document.Fruits.Select(f => f.Id).ToHashSet().SetEquals(carved.Fruits.Select(f => f.Id)),
            "Delete a brush without releasing the curve");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(painted), "Undo brush deletion and width");
        ui.DownMap(2000, 384); ui.MoveMap(2000, 130); ui.UpMap(2000, 130);
        Check(view.Document.Fruits.Any(f => f.TimeMs == 2000 && f.X == 384)
            && view.Document.Fruits.All(f => f.TimeMs != 2000 || f.X != 128), "Move brush endpoint across cut");
        ui.ClickText(L.Get("dtb.selectGrid"));
        ui.ClickText(L.Get("dtb.break"));
        Check(view.Document.DtbGrids.Count == 0 && view.Document.Fruits.All(f => f.Dtb is null), "Break clears hidden content");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(painted), "Undo brush edit");
        ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(carved), "Undo brush");
        ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(grid), "Undo cut");
        ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(map), "Undo grid");

        Mode(3, "dtb.rect");
        ui.DownMap(1000, 112); ui.MoveMap(2000, 144); ui.UpMap(2000, 144);
        Mode(3, "dtb.carve");
        ui.ClickMap(1000, 128); ui.ClickMap(2000, 128); ui.Key(13);
        Check(view.Document.Fruits.Count == 1 && view.Document.DtbGrids.Single().Hidden.Count == 9, "Empty rectangle retains cells");
        ui.ClickMap(1000, 120); ui.ClickMap(2000, 120); ui.Key(13);
        Check(view.Document.DtbGrids.Single().Cuts.Count == 2, "Retain fully overlapping cuts");
        var empty = ProjectSerializer.Read(ProjectSerializer.Serialize(view.Document));
        ui.LoadDocument(empty);
        if (!view.AspireActive) ui.ClickText(L.Get("aspire.mode"));
        if (!view.DodgeActive) ui.ClickText(L.Get("aspire.dtb"));
        ui.Key('1');
        ui.DownMap(2000, 128); ui.MoveMap(2000, 352); ui.UpMap(2000, 352);
        Check(view.Document.DtbGrids.Single().Cuts[0].Path.Nodes[^1].X > 340 && view.Document.Fruits.Count == 1,
            "Reopen and move a fully overlapped lane");
        ui.DownMap(2000, 120); ui.MoveMap(2000, 320); ui.UpMap(2000, 320);
        Check(view.Document.Fruits.Any(f => f.X == 128 && f.TimeMs == 2000), "Moving both lanes restores cells");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(empty), "Undo both lanes");
        ui.ClickMap(1750, 128); ui.Key('C', ctrl: true); ui.Key('V', ctrl: true);
        Check(view.Document.DtbGrids.Single().Cuts.Count == 3 && view.Document.Fruits.Count == 1
            && ui.Canvas.Texts.Any(t => t.Value == "3 / 3"), "Paste into a completely carved grid");
        ui.DownMap(1750, 128); ui.MoveMap(1750, 352); ui.UpMap(1750, 352);
        Check(view.Document.DtbGrids.Single().Cuts.Last().Path.Nodes.All(n => Math.Abs(n.X - 352) < .01)
            && view.Document.Fruits.Count == 1, "Drag the focused duplicate while other paths cover every cell");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(view.Document.ContentEquals(empty), "Undo overlapping paste and movement");
        ui.ClickMap(2000, 128); ui.Key(46);
        Check(view.Document.Fruits.Count == 1 && view.Document.DtbGrids.Single().Cuts.Count == 1,
            "A fully overlapping lane keeps all cells hidden after deletion");
        ui.Key('Z', ctrl: true);
        ui.ClickMap(2000, 128); ui.ClickText(L.Get("dtb.selectGrid")); ui.Key(46);
        Check(view.Document.DtbGrids.Count == 0, "Delete empty grid");

        var withLegacy = crossed.DeepClone();
        withLegacy.DerandomizeDroplets = true;
        var imported = new ImportedSlider { X = 128, Y = 192, TimeMs = 4000, PathType = 'L', PixelLength = 128 };
        imported.ControlPoints.AddRange([new(128, 192), new(256, 192)]);
        withLegacy.ImportedSliders.Add(imported);
        ui.LoadDocument(withLegacy);
        if (!view.AspireActive) ui.ClickText(L.Get("aspire.mode"));
        if (!view.DodgeActive) ui.ClickText(L.Get("aspire.dtb"));
        ui.Key('1');
        ui.DownMap(1500, 160); ui.MoveMap(1500, 384); ui.UpMap(1500, 384);
        Check(view.Document.Fruits.All(f => f.TimeMs != 1500 || f.X != 384) && !view.ErrorVisible,
            "Assist palette survives a recut while legacy droplets refresh");
        ui.Key('C', ctrl: true); ui.Key('V', ctrl: true);
        Check(view.Document.DtbGrids.Single().Cuts.Count == 3 && !view.ErrorVisible
            && ui.Canvas.Texts.Any(t => t.Value == "3 / 3"), "Keep the pasted cut selected through droplet refresh");
        ui.DownMap(2000, 490); ui.MoveMap(1800, 360); ui.UpMap(1800, 360);
        Check(view.SelectedObjectIds.Count > 0 && view.SelectedObjectIds.All(id => view.Document.Fruits.Any(f => f.Id == id))
            && !view.ErrorVisible && view.PrepareFileOperation(), "Deferred grid refresh selects only live parents");
        Check(ProjectSerializer.ReadProject(ProjectSerializer.Serialize(view.CaptureProject())).Difficulties[0].Document.ContentEquals(view.Document),
            "Project saves after recutting and resizing with imported sliders");

        var variable = new MapDocument { DurationMs = 10000, BeatLengthMs = 500 };
        variable.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500 });
        variable.TimingPoints.Add(new() { TimeMs = 1500, BeatLengthMs = 400 });
        ui.LoadDocument(variable);
        if (!view.AspireActive) ui.ClickText(L.Get("aspire.mode"));
        if (!view.DodgeActive) ui.ClickText(L.Get("aspire.dtb"));
        ui.SetSnapDivisor(2);
        Mode(2, "dtb.both");
        ui.ClickMap(1000, 256); ui.ClickMap(2100, 256); ui.Key(13);
        var times = new double[] { 1000, 1250, 1500, 1700, 1900, 2100 };
        Check(view.Document.Fruits.Select(f => f.TimeMs).Distinct().SequenceEqual(times), "Corridor follows red lines at 1/2");
        ui.SetSnapDivisor(4); ui.Key('1'); ui.ClickMap(1000, 192);
        Check(view.SelectedObjectIds.Count == 38, "Select via slider head");
        SetDimension("dtb.step", 48);
        Check(view.Document.Fruits.Select(f => f.TimeMs).Distinct().SequenceEqual(times), "Inspector retains authored subdivision");
        var original = view.Document.DeepClone();
        Check(view.CopySelection(), "Copy DTB");
        view.UpdateTransport(2500, 10000, true, false, false, null, "fixture.wav");
        Check(view.PasteSelection(), "Paste DTB " + view.StatusMessage); ui.Paint();
        Check(view.SelectedObjectIds.Count == original.Fruits.Count + 2 &&
            view.Document.Tracks.Select(t => t.Dtb?.Group).Distinct().Count() == 2, "Independent paste group");
        ui.Key(46);
        Check(view.Document.ContentEquals(original), "Delete pasted element without the original");

        void CheckPathMovement()
        {
            var source = crossed.DtbGrids.Single();
            var line = source.Cuts[1].Path;
            double x = CurveMath.PositionAtTime(line, 1750);
            ui.ClickMap(1750, x);
            ui.DownMap(1750, x); ui.MoveMap(1875, x + 128);
            Check(view.Document.ContentEquals(crossed) && !view.CanCopySelection, "Whole cut preview is detached");
            ui.Key(27); ui.UpMap(1875, x + 128);
            Check(view.Document.ContentEquals(crossed), "Cancel whole cut movement");
            ui.DownMap(1750, x); ui.MoveMap(1875, x + 128); ui.UpMap(1875, x + 128);
            var moved = view.Document.DeepClone();
            var frame = moved.DtbGrids.Single();
            Check(frame.Start == source.Start && frame.End == source.End && frame.Cuts.Count == 2
                && frame.Cuts[1].Path.Id == line.Id && frame.Cuts[1].Path.Nodes.Zip(line.Nodes).All(pair =>
                    Math.Abs(pair.First.TimeMs - pair.Second.TimeMs - 125) < .01 && Math.Abs(pair.First.X - pair.Second.X - 128) < .01),
                "Drag only the selected line in time and X");
            var expected = grid.Fruits.Where(f => f.Dtb is not null && frame.Cuts.Any(c =>
                Math.Abs(f.X - CurveMath.PositionAtTime(c.Path, f.TimeMs)) < c.Gap / 2)).Select(f => f.Id).ToHashSet();
            Check(expected.SetEquals(frame.Hidden.Select(f => f.Id)) && moved.Fruits.Count + expected.Count == grid.Fruits.Count
                && moved.Fruits.Select(f => f.Id).ToHashSet().SetEquals(grid.Fruits.Select(f => f.Id).Except(expected))
                && moved.Fruits.Any(f => f.X == 256 && f.TimeMs == 1875)
                && moved.Fruits.All(f => f.X != 192 || f.TimeMs != 1500), "Restore free cells and retain intersections");
            ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(crossed), "Undo whole cut drag");
            ui.Key('Y', ctrl: true); Check(view.Document.ContentEquals(moved), "Redo whole cut drag");
            ui.Key('Z', ctrl: true);

            string clipboard = "";
            view.RequestCopyText = text => clipboard = text;
            view.RequestPasteObjects = () => view.PasteClipboardText(clipboard);
            ui.ClickMap(1500, 160);
            Check(view.CanCopySelection, "Can copy a single path");
            ui.Key('C', ctrl: true);
            Check(view.CanPasteSelection && clipboard.Contains(L.Get("dtb.carve")) && view.Document.ContentEquals(crossed),
                "Copy path independently of the grid");
            SetDimension("dtb.gap", 48);
            ui.Key('V', ctrl: true);
            var copy = view.Document.DtbGrids.Single().Cuts.Last();
            var original = source.Cuts[0];
            Check(ui.Canvas.Texts.Any(t => t.Value == "3 / 3") && copy.Path.Id != original.Path.Id && copy.Gap == original.Gap
                && copy.Path.Nodes.Zip(original.Path.Nodes).All(pair => pair.First.Id != pair.Second.Id
                    && pair.First.TimeMs == pair.Second.TimeMs && pair.First.X == pair.Second.X + 64
                    && pair.First.HandleIn == pair.Second.HandleIn && pair.First.HandleOut == pair.Second.HandleOut),
                "Paste an independent path snapshot one step away and focus it " + view.StatusMessage);
            ui.Key(46);
            Check(view.Document.DtbGrids.Single().Cuts.Select(c => c.Gap).SequenceEqual([48d, 128d]), "Delete only pasted cut");
            ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
            Check(view.Document.ContentEquals(crossed), "Undo path paste and width");
            Mode(3, "dtb.rect");
            ui.DownMap(4000, 490); ui.MoveMap(3000, 84); ui.UpMap(3000, 84);
            var two = view.Document.DeepClone();
            ui.Key('1');
            Check(!view.PasteSelection() && view.Document.ContentEquals(two), "A cut requires a selected target");
            ui.ClickMap(3500, 448); ui.Key('V', ctrl: true);
            var result = view.Document.DeepClone();
            var destination = result.DtbGrids.Last();
            var pastedCut = destination.Cuts.Single();
            Check(pastedCut.Path.Id != copy.Path.Id && pastedCut.Gap == original.Gap
                && pastedCut.Path.Nodes.Zip(original.Path.Nodes).All(pair =>
                    Math.Abs(pair.First.TimeMs - pair.Second.TimeMs - 2000) < .001 && Math.Abs(pair.First.X - pair.Second.X - 64) < .001)
                && destination.Hidden.Any(f => f.TimeMs == 3500 && f.X == 192)
                && result.DtbGrids[0].Hidden.Select(f => f.Id).SequenceEqual(source.Hidden.Select(f => f.Id))
                && ProjectSerializer.Read(ProjectSerializer.Serialize(result)).ContentEquals(result),
                "Paste into another grid using its time and X origin without touching the source");
            ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(two), "Undo cross-grid paste");
            ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(crossed), "Undo destination grid");
            view.RequestCopyText = null;
            view.RequestPasteObjects = null;
        }

        void Mode(int index, string key)
        {
            var button = view.ToolButtonBounds[index];
            view.PointerMove(button.X + 8, button.Y + 8, false, false); ui.Paint();
            var label = ui.Canvas.Texts.Last(t => t.Value == L.Get(key) && t.X > button.X + 60);
            ui.Click(label.X + 3, label.Y + 4);
        }

        void SetDimension(string key, int value)
        {
            var label = ui.Canvas.Texts.Single(t => t.Value == L.Get(key));
            ui.Click(label.X + 90, label.Y + 4); ui.Key('A', ctrl: true); ui.Type(value.ToString()); ui.Key(13);
        }
    }

    private static void CheckExperimentalSetting(MapDocument original)
    {
        var ui = new Ui(false);
        var view = ui.View;
        ui.LoadDocument(original.DeepClone());
        ui.Key('1');
        bool Visible(string key) => ui.Canvas.Texts.Any(t => t.Value == L.Get(key));
        void Toggle(bool apply)
        {
            view.OpenSettings(); ui.Paint();
            var tab = view.ExperimentalSettingsBounds;
            ui.Click(tab.X + 8, tab.Y + 8);
            var toggle = view.AspireMappingToggleBounds;
            ui.Click(toggle.X + 8, toggle.Y + 8);
            if (apply) view.ApplySettings(persist: false);
            ui.Key(27);
            Check(!view.IsDirty && view.Document.ContentEquals(original), "Aspire visibility preserves existing grid data");
        }

        ui.ClickMap(1750, 448);
        Check(!Visible("aspire.mode") && !Visible("dtb.inspector") && !view.AspireActive
            && view.SamplesetBounds.Y == view.MappingCanvasSelectorBounds.Y + 64, "Standard Catch palette on existing Aspire map");
        ui.MoveMap(2000, 490);
        Check(view.DiagonalResizeCursor == 0, "Hidden grid has no resize handles");
        Toggle(false);
        Check(!Visible("aspire.mode"), "Cancelling an opt-in leaves the palette hidden");
        Toggle(true);
        Check(Visible("aspire.mode") && !view.AspireActive, "Opt-in exposes the Aspire button");
        ui.ClickText(L.Get("aspire.mode")); ui.ClickText(L.Get("aspire.dtb"));
        ui.Key('1'); ui.ClickMap(1500, 160); ui.Key('C', ctrl: true);
        Check(view.DodgeActive && Visible("dtb.deletePath") && view.CanPasteSelection, "Select and copy an existing path");
        Toggle(false);
        Check(view.DodgeActive && Visible("dtb.deletePath"), "Cancelling opt-out keeps the active tools");
        Toggle(true);
        Check(!view.AspireActive && !view.DodgeActive && !view.CanPasteSelection && !Visible("aspire.mode")
            && !Visible("dtb.inspector") && view.SamplesetBounds.Width > 0, "Opt-out closes all Aspire controls");
        ui.ClickMap(1750, 448); ui.ClickMap(1500, 160);
        Check(!Visible("dtb.inspector") && !Visible("dtb.deletePath"), "Existing cuts cannot be picked when disabled");
        Toggle(true);
        Check(Visible("aspire.mode") && !view.AspireActive && !view.DodgeActive, "Re-enabling starts with the standard tools");
    }

    private static void CheckDodge()
    {
        ConvertedCatchObject Note(double time, double x) => new(Guid.NewGuid(), 0, CatchObjectKind.Fruit, time, x, x, x, 0, true);
        var notes = new List<ConvertedCatchObject> { Note(500, 256) };
        for (int x = 0; x <= 384; x += 64) notes.Add(Note(510, x));
        var route = CatchAutoPreview.Dodge(notes, 5);
        Check(route.At(500).X > 410 && Math.Abs(route.At(510).X - route.At(500).X) <= 10, "Plan ahead at dash speed");
        Check(notes.All(n => Math.Abs(route.At(n.TimeMs).X - n.X) > CatchSize.CatchWidth(5) / 2), "Find a safe route");
        var ends = new HashSet<(Guid, int)>();
        Check(!new CatchPlatePreview(notes, route, 5, ends, true).At(515, route.At(515).X).Any(), "No avoided notes stacked");
        var ui = new Ui(false);
        ui.View.LibrarySettings.ExperimentalAspireMapping = true;
        var map = new MapDocument { DurationMs = 10000, CircleSize = 5 };
        map.Fruits.Add(new() { TimeMs = 1000, X = 256 });
        ui.LoadDocument(map); ui.OpenPreview();
        ui.View.UpdateTransport(1000, 10000, true, false, false, null, null); ui.Paint();
        Check(ui.View.PreviewCatcherX == 256, "Ordinary preview catches the centre fruit");
        ui.ClickText(L.Get("aspire.mode")); ui.ClickText(L.Get("aspire.dtb"));
        Check(Math.Abs(ui.View.PreviewCatcherX - 256) > CatchSize.CatchWidth(5) / 2, "DTB invalidates preview route");
        ui.ClickText(L.Get("aspire.dtb"));
        Check(ui.View.PreviewCatcherX == 256 && ui.View.Document.ContentEquals(map), "Ordinary preview restored");
        var unavoidable = new[] { Note(5, 256) };
        route = CatchAutoPreview.Dodge(unavoidable, 5);
        Check(Math.Abs(route.At(5).X - 256) <= 5
            && new CatchPlatePreview(unavoidable, route, 5, ends, true).At(6, route.At(6).X).Any(), "Catch unavoidable fruit");
    }

    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
}
