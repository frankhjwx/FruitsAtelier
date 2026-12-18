using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class DifficultyTabTests
{
    public static void SortAscending()
    {
        Check(!new EditorView(false).StarRatingsRefreshing, "An empty editor does not request sorting redraws");
        var hard = new MapDocument { IsDemo = false, DurationMs = 20000 };
        for (int i = 0; i < 100; i++) hard.Fruits.Add(new() { TimeMs = 1000 + i * 100, X = i % 2 == 0 ? 20 : 490 });
        var project = BeatmapProject.FromDocuments([hard, new() { IsDemo = false }, new() { IsDemo = false }]);
        project.Difficulties[0].Name = "Hard";
        project.Difficulties[1].Name = "Blank A";
        project.Difficulties[2].Name = "Blank B";
        var view = new EditorView(false); view.LoadProject(project);
        var before = view.CaptureProject();
        var canvas = new RecordingCanvas();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        do
        {
            canvas.Clear(); view.Render(canvas, 1440, 900);
            if (!view.StarRatingsRefreshing) break;
            Thread.Sleep(10);
        } while (DateTime.UtcNow < deadline);
        Check(!view.StarRatingsRefreshing, "Automatic sorting waits for completed SR calculations");
        var names = canvas.Texts.Where(t => t.Y == 54 && new[] { "Hard", "Blank A", "Blank B" }.Contains(t.Value))
            .OrderBy(t => t.X).Select(t => t.Value).ToArray();
        Check(names.SequenceEqual(new[] { "Blank A", "Blank B", "Hard" }), "Ascending SR keeps ties stable");
        Check(view.ActiveDifficultyIndex == 0 && view.CurrentDifficultyName == "Hard", "Sorting retains active difficulty");
        var after = view.CaptureProject();
        Check(before.Difficulties.Zip(after.Difficulties).All(pair => pair.First.Id == pair.Second.Id
            && pair.First.Document.ContentEquals(pair.Second.Document)) && !view.IsDirty, "Sorting preserves project content and storage order");
        view.KeyDown(9, true, false); view.KeyUp(9);
        Check(view.CurrentDifficultyName == "Blank A", "Ctrl Tab traverses displayed order");
        view.KeyDown(9, true, true); view.KeyUp(9);
        Check(view.CurrentDifficultyName == "Hard", "Ctrl Shift Tab traverses displayed order backwards");
        var blank = canvas.Texts.Single(t => t.Value == "Blank B");
        view.PointerDown(blank.X + 2, blank.Y + 2, 0, false, false);
        view.PointerUp(blank.X + 2, blank.Y + 2, 0);
        Check(view.CurrentDifficultyName == "Blank B", "Sorted tab clicks target the original difficulty");
        view.SwitchDifficulty(0);
        var history = (EditorHistory)typeof(EditorView).GetProperty("history",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;
        history.Begin("Clear fruits"); view.Document.Fruits.Clear(); history.Commit();
        Settle();
        names = Names();
        Check(names.SequenceEqual(new[] { "Blank A", "Blank B", "Hard" }), "Equal ratings retain display order after edits");
        history.Undo(); Settle();
        Check(Names().SequenceEqual(new[] { "Blank A", "Blank B", "Hard" }), "Undo refreshes automatic sorting");
        view.SwitchDifficulty(1);
        history = (EditorHistory)typeof(EditorView).GetProperty("history",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;
        history.Begin("Add harder fruits");
        for (int i = 0; i < 150; i++) view.Document.Fruits.Add(new() { TimeMs = 1000 + i * 50, X = i % 2 == 0 ? 0 : 512 });
        history.Commit(); Settle();
        Check(Names().SequenceEqual(new[] { "Blank B", "Hard", "Blank A" }), "SR changes automatically reorder tabs");
        Check(view.ActiveDifficultyIndex == 1, "Automatic reordering keeps the edited difficulty active");
        history.Undo(); Settle();
        Check(Names().SequenceEqual(new[] { "Blank B", "Blank A", "Hard" }), "Undo automatically reorders by restored SR");
        view.LoadProject(project); Settle();
        Check(Names().SequenceEqual(new[] { "Blank A", "Blank B", "Hard" }), "Opening a project automatically sorts its difficulties");
        Check(!view.StarRatingsRefreshing, "Completed sorting leaves the editor idle");

        string[] Names() => canvas.Texts.Where(t => t.Y == 54 && new[] { "Hard", "Blank A", "Blank B" }.Contains(t.Value))
            .OrderBy(t => t.X).Select(t => t.Value).ToArray();
        void Settle()
        {
            var until = DateTime.UtcNow.AddSeconds(30);
            do
            {
                canvas.Clear(); view.Render(canvas, 1440, 900);
                if (!view.StarRatingsRefreshing) return;
                Thread.Sleep(10);
            } while (DateTime.UtcNow < until);
            throw new Exception("Automatic SR sorting did not finish.");
        }
    }

    public static void ReorderAndPin()
    {
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var project = BeatmapProject.FromDocuments(Enumerable.Range(0, 4).Select(_ => new MapDocument { IsDemo = false }));
                for (int i = 0; i < 4; i++) project.Difficulties[i].Name = "Tab " + i;
                var view = new EditorView(false); view.LoadProject(project);
                var baseline = view.CaptureProject();
                var canvas = new RecordingCanvas();
                Settle();
                Drag("Tab 3", "Tab 0", cancel: true);
                Check(Names().SequenceEqual(new[] { "Tab 0", "Tab 1", "Tab 2", "Tab 3" }), "Escape restores the initial tab order");
                Drag("Tab 3", "Tab 0", lostCapture: true);
                Check(Names().SequenceEqual(new[] { "Tab 0", "Tab 1", "Tab 2", "Tab 3" }), "Lost capture restores the initial tab order");
                Drag("Tab 3", "Tab 0");
                Check(Names().SequenceEqual(new[] { "Tab 3", "Tab 0", "Tab 1", "Tab 2" }), "Nonoverflow tabs reorder live and retain order on release");
                Pin("Tab 2"); Pin("Tab 1");
                Check(Names().Take(2).SequenceEqual(new[] { "Tab 2", "Tab 1" }), "Pinned tabs precede ordinary tabs");
                Drag("Tab 0", "Tab 2");
                Check(Names().Take(2).SequenceEqual(new[] { "Tab 2", "Tab 1" }), "Ordinary tabs cannot cross the pinned group");
                Drag("Tab 1", "Tab 2");
                Check(Names().Take(2).SequenceEqual(new[] { "Tab 1", "Tab 2" }), "Pinned tabs can reorder within their group");
                Pin("Tab 1", unpin: true);
                Check(Names()[0] == "Tab 2" && Names()[1] == "Tab 1", "Unpin moves the tab behind the pinned group");
                Check(!view.IsDirty, "Reordering and pinning leave the project clean");
                var retained = Names();
                view.Document.Fruits.Add(new() { X = 20, TimeMs = 1000 }); Settle();
                Check(Names().SequenceEqual(retained), "Rating refresh preserves manual order and pins");
                view.Document.Fruits.Clear(); Settle();
                view.KeyDown(9, true, false); view.KeyUp(9);
                Check(view.CurrentDifficultyName == "Tab 3", "Keyboard navigation follows the manually ordered strip");
                view.AddDifficulty(); Paint(); Settle();
                Check(Names().SequenceEqual(retained), "Adding a difficulty retains existing order and pins");
                Check(baseline.Difficulties.Zip(view.CaptureProject().Difficulties).All(pair => pair.First.Id == pair.Second.Id
                    && pair.First.Document.ContentEquals(pair.Second.Document)), "Tab preferences preserve storage identities and map content");
                view.LoadProject(project); Settle();
                Check(Names().SequenceEqual(new[] { "Tab 0", "Tab 1", "Tab 2", "Tab 3" }) && !view.IsDirty, "Opening a project resets session tab preferences");

                void Paint() { canvas.Clear(); view.Render(canvas, 1440, 900); }
                string[] Names() => canvas.Texts.Where(t => t.Y == 54 && t.Value.StartsWith("Tab ")).OrderBy(t => t.X).Select(t => t.Value).ToArray();
                void Settle()
                {
                    var deadline = DateTime.UtcNow.AddSeconds(30);
                    do { Paint(); if (!view.StarRatingsRefreshing) return; Thread.Sleep(10); } while (DateTime.UtcNow < deadline);
                    throw new Exception("Tab rating refresh did not complete.");
                }
                void Drag(string source, string destination, bool cancel = false, bool lostCapture = false)
                {
                    Paint();
                    var start = canvas.Texts.Single(t => t.Y == 54 && t.Value == source);
                    var end = canvas.Texts.Single(t => t.Y == 54 && t.Value == destination);
                    view.PointerDown(start.X + 2, 62, 0, false, false);
                    view.PointerMove(end.X - 25, 62, false, false); Paint();
                    Check(view.WantsCapture, "Reorder captures the pointer");
                    if (cancel) { view.KeyDown(27, false, false); view.KeyUp(27); }
                    if (lostCapture) view.CancelInteraction();
                    view.PointerUp(end.X - 25, 62, 0); Paint();
                    Check(!view.WantsCapture, "Release and Escape end pointer capture");
                }
                void Pin(string name, bool unpin = false)
                {
                    Paint(); var tab = canvas.Texts.Single(t => t.Y == 54 && t.Value == name);
                    view.PointerDown(tab.X + 2, 62, 2, false, false); Paint();
                    var action = canvas.Texts.Single(t => t.Value == L.Get(unpin ? "project.unpinDifficulty" : "project.pinDifficulty"));
                    view.PointerDown(action.X + 2, action.Y + 2, 0, false, false);
                    view.PointerUp(action.X + 2, action.Y + 2, 0); Paint();
                }
            }
        }
        finally { L.SetLanguage(language); }
    }

    public static void Layout()
    {
        var project = BeatmapProject.FromDocuments(Enumerable.Range(0, 3).Select(_ => new MapDocument { IsDemo = false }));
        project.Difficulties[0].Name = "A";
        project.Difficulties[1].Name = "12345678901234567890";
        project.Difficulties[2].Name = string.Concat(Enumerable.Repeat("🍎", 17));
        var view = new EditorView(); view.LoadProject(project);
        var canvas = new RecordingCanvas(); view.Render(canvas, 1440, 900);
        var a = canvas.Texts.Single(t => t.Value == "A");
        var b = canvas.Texts.Single(t => t.Value == project.Difficulties[1].Name);
        var emoji = canvas.Texts.Single(t => t.Value == project.Difficulties[2].Name);
        Check(a.Y >= 40 && a.Y < 84 && a.Y == b.Y, "Tabs must be below the toolbar");
        Check(emoji.X - b.X > b.X - a.X, "Tab widths must follow name width");
        Check(canvas.Texts.Single(t => t.Value == "+" && t.Y < 128).X < 1100, "Tabs must not stretch across the row");
        Check(view.DifficultyRowsButton.Width == 0, "A row of full names needs no expansion control");
        Check(view.CaptureProject().Difficulties[1].Name.Length == 20, "Truncation must not alter project names");
        canvas.Clear(); view.Render(canvas, 600, 620);
        Check(view.DifficultyRowsButton.Width > 0, "Truncated names can be expanded before horizontal scrolling is necessary");
        b = canvas.Texts.Single(t => t.Y == 54 && t.Value.StartsWith("123") && t.Value.EndsWith("…"));
        view.PointerMove(b.X + 2, b.Y + 2, false, false);
        canvas.Clear(); view.Render(canvas, 600, 620);
        var tip = canvas.Texts.Single(t => t.Value == project.Difficulties[1].Name);
        view.PointerMove(b.X + 12, b.Y + 2, false, false);
        canvas.Clear(); view.Render(canvas, 600, 620);
        Check(canvas.Texts.Single(t => t.Value == project.Difficulties[1].Name).X == tip.X + 10, "Full-name tooltip follows the pointer");
        view.PointerMove(800, 300, false, false);
        canvas.Clear(); view.Render(canvas, 600, 620);
        Check(!canvas.Texts.Any(t => t.Value == project.Difficulties[1].Name), "Full-name tooltip disappears outside the tab");
    }

    public static void Editing()
    {
        var ui = new Ui();
        double initial = Rating(ui.View);
        ui.Key('F'); ui.ClickMap(1250, 480);
        var exported = OsuBeatmapWriter.Serialize(ui.View.Document);
        double expected = CatchDifficultyCalculator.Calculate(CatchDifficultyObjects.Create(exported.ReadBack),
            ui.View.Document.CircleSize).StarRating;
        double displayed = ui.View.CurrentStarRating ?? 0;
        Check(displayed == initial || Math.Abs(displayed - expected) < 1e-12,
            "Edits show the cached rating while pending or the correct completed result");
        double changed = Rating(ui.View);
        Check(Math.Abs(changed - expected) < 1e-12, "Completed stars match exported lazer difficulty events");
        Check(initial != changed, "Object edits must recalculate difficulty");
        ui.Key('Z', ctrl: true);
        Check(Math.Abs(Rating(ui.View) - initial) < 1e-12, "Undo restores rating");
        ui.Key('B'); ui.ClickMap(1750, 240);
        Check(ui.View.CurrentStarRating == initial && ui.View.CurrentStarRatingRefreshing, "Unfinished drafts retain cached stars and indicate pending refresh");
        ui.Key(27);
        double originalCs = ui.View.Document.CircleSize;
        ui.SetCs("8");
        Check(Rating(ui.View) != initial, "CS must affect rating");
        ui.SetCs(originalCs.ToString(System.Globalization.CultureInfo.InvariantCulture));
        ui.View.AddDifficulty(); ui.Paint();
        Check(Rating(ui.View) == 0, "Blank difficulty is zero stars");
        ui.Key(9, ctrl: true, shift: true);
        Check(ui.View.ActiveDifficultyIndex == 0 && Rating(ui.View) == initial, "Ctrl Shift Tab restores previous difficulty");
    }

    public static void PreviewRatings()
    {
        string originalLanguage = L.Language;
        var view = new EditorView();
        var canvas = new RecordingCanvas();
        view.Render(canvas, 1440, 900);
        view.PointerDown(view.PreviewToggleBounds.X + 5, view.PreviewToggleBounds.Y + 5, 0, false, false);
        view.PointerUp(view.PreviewToggleBounds.X + 5, view.PreviewToggleBounds.Y + 5, 0);
        Rating(view);
        foreach (string language in L.AvailableLanguages)
        {
            L.SetLanguage(language);
            foreach (int mod in new[] { 0, 1, 2 })
            {
                canvas.Clear(); view.Render(canvas, 1440, 900);
                view.LibrarySettings.TestplayMods = mod switch { 1 => CatchMods.Easy, 2 => CatchMods.HardRock, _ => CatchMods.None };
                canvas.Clear(); view.Render(canvas, 1440, 900);
                var exported = OsuBeatmapWriter.Serialize(view.Document);
                var objects = CatchDifficultyObjects.Create(exported.ReadBack, hardRock: mod == 2);
                double expected = CatchDifficultyCalculator.Calculate(objects, view.PreviewCircleSize).StarRating;
                Check(Math.Abs(view.PreviewStarRating - expected) < 1e-12, "Preview SR follows mod CS and HR positions");
                Check(!view.CurrentStarRatingRefreshing, "Switching preview mode reuses background results");
                var stats = canvas.Texts.Single(t => t.Value == L.Get("ui.previewStats",
                    view.PreviewApproachRate.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), view.PreviewCircleSize.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                    mod switch { 1 => "EZ", 2 => "HR", _ => "NM" }));
                var stars = canvas.Texts.Single(t => t.Value == L.Get("preview.stars", expected));
                Check(stars.X > stats.X && stars.Y == stats.Y, "SR appears at the right of the stats row");
            }
        }
        L.SetLanguage(originalLanguage);
    }

    private static double Rating(EditorView view)
    {
        double value = view.CurrentStarRating ?? 0;
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (view.CurrentStarRatingRefreshing && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10); value = view.CurrentStarRating ?? 0;
        }
        Check(!view.CurrentStarRatingRefreshing, "Rating calculation completes");
        return value;
    }

    public static void AsyncRatings()
    {
        var view = new EditorView(); view.NewProject();
        Check(view.CurrentStarRating == 0 && view.CurrentStarRatingRefreshing, "First calculation shows a zero placeholder and refresh state");
        Check(Rating(view) == 0 && !view.CurrentStarRatingFailed, "A calculated zero is a completed result");
        var document = view.Document;
        for (int i = 0; i < 400; i++) document.Fruits.Add(new Fruit { X = i % 2 == 0 ? 20 : 490, TimeMs = i * 100 });
        Check(view.CurrentStarRating == 0 && view.CurrentStarRatingRefreshing, "Large edits retain the last result");
        document.Fruits.Clear();
        Check(Rating(view) == 0, "An outdated nonzero calculation cannot overwrite a newer blank map");
        document.CircleSize = -1;
        _ = view.CurrentStarRating;
        Check(Rating(view) == 0 && view.CurrentStarRatingFailed, "Failure keeps cached value and stops the spinner");
        document.CircleSize = 5;
        Check(Rating(view) == 0 && !view.CurrentStarRatingFailed, "A corrected map retries and clears failure");
        document.Fruits.Add(new Fruit { X = 20, TimeMs = 100 });
        _ = view.CurrentStarRating;
        view.NewProject();
        Check(Rating(view) == 0, "Replacing a project cannot accept the previous project's pending result");
    }

    public static void Overflow()
    {
        var project = BeatmapProject.FromDocuments(Enumerable.Range(0, 12).Select(_ => new MapDocument { IsDemo = false }));
        for (int i = 0; i < 12; i++) project.Difficulties[i].Name = "Diff " + i;
        var view = new EditorView(); view.LoadProject(project);
        var canvas = new RecordingCanvas(); view.Render(canvas, 980, 620);
        Check(canvas.Texts.Any(t => t.Value == "Diff 0") && !canvas.Texts.Any(t => t.Value == "Diff 11"), "Overflow clips hidden tabs");
        for (int i = 0; i < 12; i++) view.Wheel(400, 62, -120, false);
        canvas.Clear(); view.Render(canvas, 980, 620);
        var last = canvas.Texts.Single(t => t.Value == "Diff 11");
        view.PointerDown(last.X + 2, last.Y + 2, 0, false, false);
        view.PointerUp(last.X + 2, last.Y + 2, 0);
        Check(view.ActiveDifficultyIndex == 11 && !view.IsDirty, "Scrolled tabs remain clickable and clean");
        view.Render(canvas, 1440, 900);
        canvas.Clear(); view.Render(canvas, 980, 620);
        Check(canvas.Texts.Any(t => t.Value == "Diff 11"), "Resize keeps selected tab visible");
        view.KeyDown(9, true, false); canvas.Clear(); view.Render(canvas, 980, 620);
        Check(view.ActiveDifficultyIndex == 0 && canvas.Texts.Any(t => t.Value == "Diff 0"), "Keyboard wraps and reveals current tab");
        var first = canvas.Texts.Single(t => t.Value == "Diff 0");
        view.PointerDown(first.X + 60, first.Y + 2, 0, false, false);
        for (int i = 0; i < 80; i++)
        {
            view.PointerMove(920, 62, false, false);
            canvas.Clear(); view.Render(canvas, 980, 620);
        }
        view.PointerUp(920, 62, 0);
        canvas.Clear(); view.Render(canvas, 980, 620);
        Check(view.ActiveDifficultyIndex == 0 && !view.IsDirty && canvas.Texts.Any(t => t.Value == "Diff 11"),
            "Dragging at the overflow edge reveals distant tabs without switching or editing difficulties");
        var plus = canvas.Texts.Single(t => t.Value == "+" && t.Y < 128);
        view.PointerDown(plus.X + 2, plus.Y + 2, 0, false, false); canvas.Clear(); view.Render(canvas, 980, 620);
        var add = canvas.Texts.Single(t => t.Value == L.Get("project.add"));
        view.PointerDown(add.X + 2, add.Y + 2, 0, false, false);
        canvas.Clear(); view.Render(canvas, 980, 620);
        Check(view.DifficultyCount == 12, "Adding a difficulty waits for its synchronization choice");
        add = canvas.Texts.Last(t => t.Value == L.Get("project.add"));
        view.PointerDown(add.X + 2, add.Y + 2, 0, false, false);
        Check(view.DifficultyCount == 13 && view.ActiveDifficultyIndex == 12, "Plus menu adds and selects a difficulty");
    }
    public static void MultipleRows()
    {
        var language = L.Language;
        try
        {
            foreach (var locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var view = new EditorView(false);
                var canvas = new RecordingCanvas();
                Load(16);
                var toggle = view.DifficultyRowsButton;
                Check(toggle.Width > 0 && Tab(15).Width == 0, "Large sets start in one row");
                view.PointerMove(toggle.X + 4, toggle.Y + 4, false, false); Paint();
                Check(canvas.Texts.Any(t => t.Value == L.Get("project.expandDifficultyTabs")), "Expand hint follows the language");
                Click(toggle);
                Check(Enumerable.Range(0, 16).All(i => Tab(i).Width > 0) && Tab(15).Y > 84
                    && canvas.Texts.Any(t => t.Value == L.Get("project.collapseDifficultyTabs")), "Expanded rows reveal full names and the collapse hint");
                var start = Tab(15); var end = Tab(0);
                view.PointerDown(start.X + 10, start.Y + 10, 0, false, false);
                view.PointerMove(end.X + 4, end.Y + 10, false, false); Paint();
                Check(Tab(15) == end, "A drag crosses rows in display order");
                Escape();
                Check(Tab(15) == start && !view.WantsCapture, "Escape cancels a multi-row drag without closing the rows");
                Click(Tab(15), 2);
                var pin = canvas.Texts.Single(t => t.Value == L.Get("project.pinDifficulty"));
                Click(new(pin.X, pin.Y, 8, 8));
                Check(Tab(15).X == end.X && Tab(15).Y == end.Y, "A lower-row context menu pins its own tab");
                Click(Tab(14));
                Check(view.ActiveDifficultyIndex == 14 && Tab(14).Y > 84 && !view.IsDirty, "A lower row switches without closing or editing");
                Click(toggle);
                Check(Tab(14).Y == 46 && Tab(15).Width == 0, "Collapse reveals the selected difficulty");
                Click(toggle); Click(new(450, 550, 8, 8));
                Check(Tab(14).Y == 46 && !view.WantsCapture && !view.IsDirty, "Outside click dismisses without starting an edit");

                Load(96);
                Click(toggle);
                var rows = Visible().Select(r => r.Y).Distinct().Count();
                Check(rows == (int)(620 * .6 / 44) && Visible().Max(r => r.Bottom) <= 40 + 620 * .6
                    && Tab(95).Width == 0 && view.DifficultyRowsButton == toggle, "Only complete rows fit within 60% and the toggle stays fixed");
                var playhead = view.PlayheadMs;
                view.Wheel(400, 160, -120, false); Paint();
                Check(Tab(0).Width == 0 && view.PlayheadMs == playhead, "Wheel scrolls one row without moving playback");
                var up = canvas.Texts.Single(t => t.Value == "▲" && t.X > 900 && t.Y < 400);
                Click(new(up.X, up.Y, 8, 8));
                Check(Tab(0).Y == 46, "The row arrow returns to the top");
                for (int i = 0; i < 96; i++) view.Wheel(400, 160, -120, false);
                Paint();
                Check(Tab(95).Width > 0 && Visible().Select(r => r.Y).Distinct().Count() == rows, "Last page remains filled");
                Click(Tab(95));
                view.KeyDown(9, true, false); view.KeyUp(9); Paint();
                Check(view.ActiveDifficultyIndex == 0 && Tab(0).Y == 46, "Ctrl+Tab reveals the first row on wrap");
                view.KeyDown(9, true, true); view.KeyUp(9); Paint(1440, 900);
                Check(view.ActiveDifficultyIndex == 95 && Tab(95).Y > 84 && Tab(95).Bottom <= 40 + 900 * .6, "Resize retains the active row");
                Paint(); Escape();
                Check(Tab(95).Y == 46 && !view.LibraryVisible && !view.IsDirty, "Escape returns to one row at the active tab");
                Click(toggle); Load(16);
                Check(Tab(15).Width == 0, "Opening another project resets expansion");
                Click(view.WorkspaceSelectorBounds);
                var timing = canvas.Texts.Single(t => t.Value == L.Get("timing.panel") && t.X < 180);
                Click(new(timing.X, timing.Y, 8, 8));
                Click(toggle); Click(Tab(15));
                Check(view.TimingPageVisible && view.ActiveDifficultyIndex == 15 && !view.IsDirty, "Rows take priority over Timing controls");
                Escape(); view.ShowHitsoundingPage(); Paint();
                Click(toggle); Click(Tab(10));
                Check(view.HitsoundingPageVisible && view.ActiveDifficultyIndex == 10 && !view.IsDirty, "Rows take priority over Hitsounding controls");

                Rect Tab(int index) => view.DifficultyTabBounds(index);
                IEnumerable<Rect> Visible() => Enumerable.Range(0, view.DifficultyCount).Select(Tab).Where(r => r.Width > 0);
                void Load(int count)
                {
                    var project = BeatmapProject.FromDocuments(Enumerable.Range(0, count).Select(_ => new MapDocument { IsDemo = false }));
                    for (int i = 0; i < count; i++) project.Difficulties[i].Name = $"Collab {i:00}";
                    view.LoadProject(project);
                    var until = DateTime.UtcNow.AddSeconds(30);
                    do { Paint(); if (!view.StarRatingsRefreshing) return; Thread.Sleep(10); } while (DateTime.UtcNow < until);
                    throw new Exception("Multi-row difficulty ratings did not settle.");
                }
                void Paint(int width = 980, int height = 620) { canvas.Clear(); view.Render(canvas, width, height); }
                void Escape() { view.KeyDown(27, false, false); view.KeyUp(27); Paint(); }
                void Click(Rect r, int button = 0)
                {
                    Check(r.Width > 0, "Click target must be visible");
                    view.PointerDown(r.X + 4, r.Y + 4, button, false, false);
                    view.PointerUp(r.X + 4, r.Y + 4, button);
                    Paint();
                }
            }
        }
        finally { L.SetLanguage(language); }
    }

    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
}
