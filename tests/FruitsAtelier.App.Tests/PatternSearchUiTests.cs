using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class PatternSearchUiTests
{
    public static void Run()
    {
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" }) Exercise(locale);
        }
        finally { L.SetLanguage(language); }
    }

    private static void Exercise(string locale)
    {
        L.SetLanguage(locale);
        var map = new MapDocument { DurationMs = 20000, BeatLengthMs = 500, SliderMultiplier = 2 };
        for (int i = 0; i < 64; i++)
            map.Fruits.Add(new() { TimeMs = 1000 + i * 125, X = i % 2 == 0 ? 100 : 185 });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        var view = ui.View;
        ui.Resize(980, 620);
        ui.ClickText(L.Get("dock.layout"));
        ui.ClickText(L.Get("patternSearch.title"));
        Wait(63);
        Check(view.CaptureDockLayouts().Mapping?.Right?.Active == "PatternSearch", "Dock layout persistence");
        Check(ui.Canvas.Circles.Any(d => view.PatternGrid.Contains(d.X, d.Y)), "No preview notes");
        var grid = view.PatternGrid;
        var matches = view.PatternMatches;
        view.Wheel(grid.X + 20, grid.Y + 30, -12000, false); ui.Paint();
        Check(ReferenceEquals(matches, view.PatternMatches) && !ui.Canvas.Texts.Any(t => t.Value == "00:01:000" && t.X >= grid.X),
            "Scroll does not rebuild the index or paint offscreen rows");
        view.Wheel(grid.X + 20, grid.Y + 30, 12000, false); ui.Paint();
        Choose(L.Get("library.sortBy", L.Get("patternSearch.hardest")), "patternSearch.time"); Wait(63);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("library.sortBy", L.Get("patternSearch.time"))), "Sort shows the active order");
        PanelClick("patternSearch.strain"); Wait(63);
        Check(view.PatternMatches.SequenceEqual(view.PatternMatches.OrderByDescending(m => m.Strain)), "Strain header sorts hardest first");
        PanelClick("ui.timeField"); Wait(63);
        grid = view.PatternGrid;
        var first = ui.Canvas.Texts.Single(t => t.Value == "00:01:000" && grid.Contains(t.X, t.Y));
        var second = ui.Canvas.Texts.Single(t => t.Value == "00:01:125" && grid.Contains(t.X, t.Y));
        Check(Math.Abs(first.X - second.X) < 1 && second.Y > first.Y + 40, "Timestamps in separate aligned rows");
        ui.Key('2');
        view.PointerDoubleClick(grid.Right - 35, second.Y + 3, false, false); ui.Paint();
        Check(view.PlayheadMs == 1125 && view.ActiveTool == "Select"
            && view.SelectedObjectIds.ToHashSet().SetEquals(map.Fruits.Skip(1).Take(5).Select(f => f.Id)),
            "Double-click anywhere in a row seeks and selects exactly the notes in that window");
        view.PointerDoubleClick(grid.X + 30, grid.Y + 25, false, false); ui.Paint();
        Check(view.PlayheadMs == 1000 && view.SelectedObjectIds.ToHashSet().SetEquals(map.Fruits.Take(5).Select(f => f.Id)),
            "Double-click replaces the previous selection");
        view.Wheel(grid.X + 20, grid.Y + 30, -120, false); ui.Paint();
        view.PointerDoubleClick(grid.X + 30, grid.Y + 25, false, false); ui.Paint();
        Check(view.PlayheadMs == 1125, "Hit testing after a one-row scroll");
        view.Wheel(grid.X + 20, grid.Y + 30, 120, false); ui.Paint();
        view.PointerDoubleClick(grid.X + 30, grid.Y + 25, false, false); ui.Paint();
        Check(view.PlayheadMs == 1000, "Return to the first row for selection");
        PanelClick("patternSearch.spacing"); Wait(63);
        foreach (string key in new[] { "minimum", "maximum", "interval" })
            Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("patternSearch." + key)), $"Missing {key} caption");
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("patternSearch.beatFraction", 4)), "Interval includes the beat unit");
        Change("1.6", "1.75"); Wait(0);
        Change("1.75", "1.6"); Wait(63);
        Choose(L.Get("patternSearch.ds"), "patternSearch.velocity"); Wait(63);
        Check(Math.Abs(view.PatternMatches[0].Spacing - .68) < 1e-6, "Absolute speed");
        Choose(L.Get("patternSearch.velocity"), "patternSearch.ds"); Wait(63);
        Check(Math.Abs(view.PatternMatches[0].Spacing - 1.7) < 1e-6, "DS units");
        Choose(L.Get("patternSearch.beat"), "patternSearch.exact"); Wait(63);
        Change("125", "124");
        Wait(0);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("patternSearch.empty")), "Empty search");
        Choose(L.Get("patternSearch.exact"), "patternSearch.intervalRange"); Wait(63);
        Change("120", "125"); Wait(63);
        Change("130", "124"); Wait(0);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("patternSearch.range")), "Reversed time bounds show the range error");
        Choose(L.Get("patternSearch.intervalRange"), "patternSearch.any"); Wait(63);
        Check(!ui.Canvas.Texts.Any(t => t.X >= view.PatternGrid.X && t.Y < view.PatternGrid.Y && t.Value is "125" or "124"),
            "Any timing hides the interval inputs");
        Change("1.8", "1.65"); Wait(0);
        Change("1.65", "1.8"); Wait(63);
        Choose(L.Get("patternSearch.any"), "patternSearch.intervalRange"); Wait(0);
        Change("124", "126"); Wait(63);
        Change("125", "125.5"); Wait(0);
        Choose(L.Get("patternSearch.intervalRange"), "patternSearch.beat"); Wait(63);
        Choose(L.Get("patternSearch.beat"), "patternSearch.intervalRange"); Wait(0);
        Change("125.5", "123"); Wait(63);
        Choose(L.Get("patternSearch.intervalRange"), "patternSearch.exact"); Wait(0);
        Change("124", "125"); Wait(63);
        grid = view.PatternGrid;
        view.PointerDoubleClick(grid.X + 20, grid.Y + 20, false, false); ui.Paint();
        Check(view.SelectedObjectIds.ToHashSet().SetEquals(map.Fruits.Take(2).Select(f => f.Id)), "Spacing selects the matched pair");
        PanelClick("inspector.type"); PanelClick("patternSearch.chain"); Wait(0);
        PanelClick("patternSearch.similar"); Wait(0);
        PanelClick("patternSearch.copy"); Wait(62);
        Check(view.PatternMatches[0].StartMs == 1125 && view.PatternMatches[1].StartMs == 1250, "Find both directions");
        Check(!view.IsDirty && view.Document.ContentEquals(map), "Searching changed the map");
        ui.ClickMap(1250, 100); ui.Key(46); Wait(60);
        ui.Key('Z', true); Wait(62);
        PanelClick("song.difficulty"); Wait(63);
        ui.LoadDocument(new MapDocument { DurationMs = 10000 });
        Wait(0);
        PanelClick("patternSearch.similar"); Wait(0);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("patternSearch.select")), "Reference survived a difficulty replacement");

        var curveMap = new MapDocument { DurationMs = 10000, BeatLengthMs = 500, SliderMultiplier = 2 };
        var track = new CurveTrack { Kind = CurveKind.Bezier };
        track.Nodes.AddRange([new() { TimeMs = 1500, X = 120, HandleOut = new(80, 40) },
            new() { TimeMs = 1750, X = 120, HandleIn = new(-80, 40) }]);
        curveMap.Tracks.Add(track);
        ui.LoadDocument(curveMap);
        PanelClick("song.difficulty"); Wait(1);
        grid = view.PatternGrid;
        view.PointerDoubleClick(grid.X + 20, grid.Y + 20, false, false); ui.Paint();
        Check(view.PlayheadMs == 1500 && view.SelectedObjectIds.SequenceEqual([track.Id]) && !view.IsDirty,
            "A curve's nested events select their parent slider once");

        void Choose(string current, string key)
        {
            var control = ui.Canvas.Texts.Single(t => t.X >= view.PatternGrid.X && t.Y < view.PatternGrid.Y && t.Value == current);
            ui.Click(control.X + 3, control.Y + 4);
            var item = ui.Canvas.Texts.Last(t => t.Value == L.Get(key));
            ui.Click(item.X + 3, item.Y + 4);
        }

        void PanelClick(string key)
        {
            var labels = ui.Canvas.Texts.Where(t => t.X >= view.PatternGrid.X && t.Y < view.PatternGrid.Y && t.Value == L.Get(key));
            var label = labels.OrderBy(t => t.Y).First();
            ui.Click(label.X + 3, label.Y + 4);
        }

        void Change(string from, string to)
        {
            var field = ui.Canvas.Texts.Single(t => t.X >= view.PatternGrid.X && t.Y < view.PatternGrid.Y && t.Value == from);
            ui.Click(field.X + 3, field.Y + 4); ui.Type(to); ui.Key(13);
        }

        void Wait(int expected)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                if (view.PatternSearchNeedsRedraw) ui.Paint();
                if (view.PatternMatches.Count == expected && !ui.Canvas.Texts.Any(t => t.Value == L.Get("gallery.loading"))) return;
                Thread.Sleep(1);
            } while (clock.ElapsedMilliseconds < 3000);
            throw new Exception($"Expected {expected} matches, found {view.PatternMatches.Count}. " +
                string.Join(", ", ui.Canvas.Texts.Where(t => t.X >= view.PatternGrid.X).Select(t => t.Value)));
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
