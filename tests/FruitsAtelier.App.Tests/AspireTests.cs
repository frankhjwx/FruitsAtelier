using FruitsAtelier.Core;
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
                Check(fruits.Length == 8 && fruits.All(f => f.TimeMs == 1000 && Math.Abs(f.X - 256) >= 58.99)
                    && fruits.Min(f => f.X) == 0 && fruits.Max(f => f.X) == 512, "Default gap and row extents");
                Check(fruits.All(f => ObjectFlags.Sounds(view.Document, f.Id).Single() == 2)
                    && ObjectFlags.Sounds(view.Document, map.Fruits[0].Id).Single() == 0, "Apply sounds only to new notes");
                Check(OsuBeatmapWriter.Serialize(view.Document).ObjectSequenceMatches, "DTB row round trip");
                ui.Key('Z', ctrl: true);
                Check(view.Document.ContentEquals(map), "Whole row undo");
                ui.Key('Y', ctrl: true); Check(view.Document.Fruits.Count == 9, "Whole row redo");
                ui.Key('Z', ctrl: true);
                Adjust("aspire.gap", 118, true);
                Adjust("aspire.pitch", 64, false);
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
                ui.DownMap(2000, 210); ui.MoveMap(2500, 290);
                Check(view.WantsCapture && view.Document.Tracks.Count == 0, "Drag preview");
                ui.Key(27); ui.UpMap(2500, 290);
                Check(!view.WantsCapture && view.Document.ContentEquals(map), "Cancel wall drag");
                ui.DownMap(2000, 210); ui.MoveMap(2500, 290); ui.UpMap(2500, 290);
                Check(view.Document.Tracks.Count == 2 && view.Document.Fruits.Count > 1, "Two walls and fruits " + view.StatusMessage);
                var output = OsuBeatmapWriter.Serialize(view.Document);
                Check(output.ObjectSequenceMatches && output.ReadBack.ImportedSliders.Count == 2, "Simultaneous walls export");
                ui.Key('Z', ctrl: true); Check(view.Document.ContentEquals(map), "Walls and row undo together");
                ui.ClickMap(2000, 4);
                Check(view.Document.Tracks.Count == 1 && view.Document.Tracks[0].Nodes[^1].TimeMs == 2500, "One beat at edge");
                ui.Key('Z', ctrl: true);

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
                ui.ClickText(L.Get("aspire.dtb")); ui.Key('B'); ui.ClickMap(2500, 256);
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
