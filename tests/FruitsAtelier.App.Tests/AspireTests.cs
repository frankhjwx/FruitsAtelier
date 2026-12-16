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
                ui.Key('Z', ctrl: true);
                Check(ui.View.Document.ContentEquals(initial), "Benchmark corridor undo");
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
                var map = new MapDocument { DurationMs = 10000, CircleSize = 5, BeatLengthMs = 500 };
                map.Fruits.Add(new() { TimeMs = 1000, X = 25 });
                ui.LoadDocument(map.DeepClone());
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
                Check(fruits.Length == 10 && fruits.All(f => f.TimeMs == 1000 && Math.Abs(f.X - 256) >= 58.99)
                    && fruits.Min(f => f.X) == 0 && fruits.Max(f => f.X) == 512, "Default gap and row extents");
                Check(fruits.All(f => ObjectFlags.Sounds(view.Document, f.Id).Single() == 2)
                    && ObjectFlags.Sounds(view.Document, map.Fruits[0].Id).Single() == 0, "Apply sounds only to new notes");
                Check(OsuBeatmapWriter.Serialize(view.Document).ObjectSequenceMatches, "DTB row round trip");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(map), "Whole row undo");
                ui.Key('Y', ctrl: true); Check(view.Document.Fruits.Count == 11, "Whole row redo");
                ui.Key('Z', ctrl: true);
                ui.ClickMap(1500, 315);
                var row = view.Document.Fruits.Skip(1).Select(f => (int)Math.Round(f.X)).Order().ToArray();
                Check(row.SequenceEqual(new[] { 0, 64, 128, 192, 256, 374, 438, 502, 512 }),
                    "Same pitch on both sides, one extra fruit at a partial edge: " + string.Join(",", row));
                ui.Key('Z', ctrl: true);
                Adjust("aspire.gap", 118, true);
                Adjust("aspire.pitch", 64, false);
                ui.Key('B'); ui.ClickMap(1500, 280); ui.ClickMap(2000, 310); ui.Key(13);
                row = view.Document.Fruits.Skip(1).Select(f => (int)Math.Round(f.X)).Order().ToArray();
                Check(row.SequenceEqual(new[] { 0, 49, 105, 161, 399, 455, 511, 512 }),
                    "Corridor side fruits use the configured step from each wall: " + string.Join(",", row));
                ui.Key('Z', ctrl: true); ui.Key('F');
                ui.ClickText(L.Get("aspire.even"));
                ui.ClickMap(1500, 256);
                var right = view.Document.Fruits.Where(f => f.X > 256).OrderBy(f => f.X).ToArray();
                Check(Math.Abs(right[0].X - 319) < .01 && right[1].X - right[0].X < right[^1].X - right[^2].X,
                    "Wider gap and inner distribution");
                ui.Key('Z', ctrl: true);
                ui.ClickText(L.Get("aspire.inner"));
                ui.ClickMap(1500, 256);
                right = view.Document.Fruits.Where(f => f.X > 256).OrderBy(f => f.X).ToArray();
                Check(right[1].X - right[0].X > right[^1].X - right[^2].X, "Outer distribution");
                ui.Key('Z', ctrl: true);
                var gap = ui.Canvas.Texts.Single(t => t.Value == L.Get("aspire.gap", 126));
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
                ui.Key('Z', ctrl: true);
                var button = view.ToolButtonBounds[2];
                view.PointerMove(button.X + 8, button.Y + 8, false, false); ui.Paint();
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
                Outline();
                fill = view.Document.Fruits.Skip(1).ToArray();
                Check(fill.Length > 10 && fill.All(f => f.TimeMs % 125 == 0)
                    && fill.GroupBy(f => f.TimeMs).Select(g => g.Min(f => f.X)).Distinct().Count() == 1, "Snapped square grid");
                ui.Key('Z', ctrl: true);

                view.RequestMediaFile = (_, answer) => answer("mask.png");
                view.DecodePaletteImage = _ => new(2, 2, [255,255,255,255, 0,0,0,0, 0,0,0,0, 0,0,0,0]);
                ui.Paint(); ui.ClickText(L.Get("aspire.image"));
                for (int i = 0; i < 500 && view.StatusMessage != L.Get("aspire.imageReady"); i++)
                { Thread.Sleep(2); ui.Paint(); }
                ui.DownMap(2000, 80); ui.UpMap(4000, 432);
                Check(view.Document.Fruits.Count > 1 && view.Document.Fruits.Skip(1).All(f => f.X <= 256.01 && f.TimeMs >= 3000),
                    "Image alpha and orientation " + view.StatusMessage);
                ui.Key('Z', ctrl: true);
                ui.ClickText(L.Get("aspire.invert")); ui.DownMap(2000, 80); ui.UpMap(4000, 432);
                Check(view.Document.Fruits.Skip(1).Any(f => f.X > 256 && f.TimeMs < 3000), "Invert mask");
                ui.Key('Z', ctrl: true);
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
