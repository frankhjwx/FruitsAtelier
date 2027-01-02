using System.Diagnostics;
using System.Text.Json;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class MultiviewTests
{
    public static void Run()
    {
        string language = L.Language;
        string root = Path.GetFullPath(Path.Combine(OperatingSystem.IsMacOS() ? "/private/tmp" : "artifacts/tests",
            "multiview-" + Guid.NewGuid().ToString("N")));
        var ui = new Ui(false);
        var view = ui.View;
        string songs = Path.Combine(root, "osu", "Songs"), workspace = Path.Combine(root, "workspace");
        Directory.CreateDirectory(workspace);
        try
        {
            L.SetLanguage("en");
            Write("Apple", "Red", "Mapper", "红苹果", 120);
            Write("Apple", "Green", "Mapper", "红苹果", 210);
            Write("Pear", "Gold", "Guest", "梨", 310);
            Write("Pear", "Silver", "Guest", "梨", 320);
            string stable = Path.GetDirectoryName(songs)!;
            string green = Path.Combine(songs, "Apple", "Green.osu");
            string hash = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(File.ReadAllBytes(green)));
            OsuCollectionTests.WriteDatabase(Path.Combine(stable, "osu!.db"), 20260924, (green, hash));
            OsuCollectionTests.WriteCollections(Path.Combine(stable, "collection.db"), "Practice", hash);
            File.WriteAllText(Path.Combine(workspace, "library-view.json"), JsonSerializer.Serialize(new
            {
                Collections = new[] { new { Id = "fa:fruit", Name = "Fruit set", Keys = new[] { Path.Combine(songs, "Apple") } } },
                FavouriteKeys = new[] { Path.Combine(songs, "Pear") }
            }));
            view.InitializeLibrary(false, new LibrarySettings { Workspace = workspace, Songs = songs, MapperUsernames = ["Mapper"] });
            var project = BeatmapProject.FromDocuments(Enumerable.Range(0, 5).Select(i =>
            {
                var map = new MapDocument { Name = "Local", IsDemo = false, DurationMs = 30000, AudioPath = Path.Combine(root, "shared.ogg") };
                map.ApproachRate = i == 4 ? 7 : 5;
                map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Effects = 1 });
                map.Fruits.Add(new() { X = 256, TimeMs = 400 });
                map.Fruits.Add(new() { X = 110, TimeMs = 600, OriginalLine = $"110,192,600,1,{(i == 4 ? 8 : 4)},0:0:0:0:" });
                SongSetup.Set(map, "Metadata", "Version", "Lane " + i);
                OsuTimeline.AddBookmark(map, 500);
                map.BookmarkAppearances[500] = new(0xCA4100u + (uint)i);
                return map;
            }).ToArray());
            view.LoadProject(project);
            ui.PaintUntilReady();
            Wait(() => !view.StarRatingsRefreshing && !view.LibraryLoading);
            view.CanReuseDifficultyAudio = _ => true;
            view.UpdateTransport(0, 30000, true, false, false, null, view.Document.AudioPath);
            ui.Paint();
            var original = view.CaptureProject();
            var upper = view.ObjectTimelineBounds;
            var lower = view.TimeDisplayBounds;
            var plot = view.CanvasPlotBounds;
            var tab = view.DifficultyTabBounds(0);
            var selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            Check(view.MultiviewVisible && Has("Active"), "Entry from the canvas selector failed.");
            Wait(() => !view.MediaNeedsRedraw);
            Check(view.ObjectTimelineBounds == upper && view.TimeDisplayBounds == lower && view.CanvasPlotBounds == plot
                && view.MappingCanvasSelectorBounds == selector && view.DifficultyTabBounds(0) == tab
                && Has(L.Get("ui.file")) && Has(L.Get("ui.edit")), "Multiview changed the editor layout outside the canvas.");
            Check(InCanvas("Lane 1") && !InCanvas("Lane 2"), "Expected two initial lanes.");
            CheckAr("-1.67");
            var kiai = ui.Canvas.Texts.Single(t => t.Value == L.Get("timeline.kiaiIndicator"));
            Check(kiai.X + kiai.MaxWidth <= plot.X, "Kiai covered a difficulty selector.");
            var scaleLock = view.CanvasScaleLockBounds;
            ui.Click(scaleLock.X + 6, scaleLock.Y + 6);
            double timeScale = view.PixelsPerMs;
            float originalWidth = ui.Plot.Width;
            var horizontal = view.CanvasAxisZoomBounds(0);
            ui.Click(horizontal.X + horizontal.Width * .45f, horizontal.Y + 6);
            Check(ui.Plot.Width > originalWidth && view.PixelsPerMs == timeScale, "Independent horizontal zoom failed.");
            CheckAr("-1.67");
            var vertical = view.CanvasAxisZoomBounds(1);
            view.PointerDown(vertical.X + vertical.Width * .7f / 1.9f, vertical.Y + 6, 0, false, false);
            ui.Paint();
            CheckAr("2.5");
            view.PointerMove(vertical.Right, vertical.Y + 6, false, false);
            ui.Paint();
            CheckAr("9");
            view.PointerUp(vertical.Right, vertical.Y + 6, 0);
            view.SetPlaybackSpeed(.5); ui.Paint();
            CheckAr("5");
            view.SetPlaybackSpeed(1);
            ui.Click(vertical.X + vertical.Width * .5f / 1.9f, vertical.Y + 6);
            Check(!view.IsDirty && view.Document.ApproachRate == 5, "Zoom edited the beatmap.");
            var wide = Frames();
            ui.Click(horizontal.X + horizontal.Width * .02f / 1.9f, horizontal.Y + 6);
            CheckContracted(2, wide);
            Check(Math.Abs(view.PixelsPerMs - timeScale) < .00001, "Narrowing the frames changed vertical zoom.");
            ui.Click(scaleLock.X + 6, scaleLock.Y + 6);
            var zoom = view.ZoomSliderBounds;
            ui.Click(zoom.X + zoom.Width * .56f, zoom.Y + 10);
            ClickCanvas("3");
            Wait(() => InCanvas("Lane 2") && !view.MediaNeedsRedraw);
            CheckUniformZoom(3);
            ClickCanvas("4");
            Wait(() => InCanvas("Lane 3") && !view.MediaNeedsRedraw);
            CheckUniformZoom(4);
            ui.Key(36);
            ui.ClickText(L.Get("movement.analysis"));
            Check(view.MovementAnalysisEnabled && MovementLines() == 4 && view.DistanceLabelBounds.Count == 4,
                $"Movement analysis missed lanes ({MovementLines()} lines, {view.DistanceLabelBounds.Count} labels).");
            Activate(1);
            Check(view.MovementAnalysisEnabled && MovementLines() == 4, "Movement analysis was lost when activating another lane.");
            ui.ClickText(L.Get("movement.analysis"));
            Activate(0);
            Check(!view.MovementAnalysisEnabled && MovementLines() == 0, "Movement analysis did not turn off for all lanes.");
            var lanes = Frames();
            view.Wheel(lanes[0].Right + 2, plot.Bottom - 35, -120, false);
            Check(view.CurrentDifficultyName == "Lane 0" && view.PlayheadMs == 0, "Scrolling the gap moved a difficulty.");
            view.Wheel(lanes[1].X + 10, plot.Bottom - 35, -120, false);
            Check(view.CurrentDifficultyName == "Lane 1" && view.PlayheadMs == 125, "The first scroll missed the target difficulty.");
            view.Wheel(lanes[0].X + 10, plot.Bottom - 35, 120, false);
            ui.Paint();
            Check(view.CurrentDifficultyName == "Lane 0" && view.PlayheadMs == 0, "Switching back lost the shared clock.");
            CheckIndependentTimelines();
            var notes = ui.Canvas.Circles.Where(d => d.Filled && d.Radius > 4 && plot.Contains(d.X, d.Y))
                .OrderBy(d => d.X).ToArray();
            Check(notes.Length == 8, $"Expected four lanes of two fruits, got {notes.Length}.");
            var fruit = notes[^1];
            view.PointerMove(fruit.X, fruit.Y, false, false);
            Check(view.CurrentDifficultyName == "Lane 0", "Hover switched the active view.");
            ui.Click(fruit.X, fruit.Y);
            Wait(() => !view.LibraryOpening);
            Check(view.CurrentDifficultyName == "Lane 3" && view.SelectedObjectIds.Contains(view.Document.Fruits[0].Id)
                && !view.IsDirty, "The first click did not activate and select the displayed note.");
            ui.Key(9, true);
            CheckTimelines(3);
            var preview = view.DockToggleBounds(false);
            ui.Click(preview.X + 8, preview.Y + 8);
            Check(view.CatchPreviewVisible, "The editor sidebar could not be opened.");
            ui.Click(lower.X + 5, lower.Y + 5);
            Check(view.TimeJumpVisible, "The editor time display did not open time jump.");
            ui.Key(27);
            Check(view.MultiviewVisible && !view.TimeJumpVisible, "Closing time jump left multiview.");
            preview = view.DockToggleBounds(false);
            ui.Click(preview.X + 8, preview.Y + 8);
            Check(view.CanvasPlotBounds == plot, "Closing the sidebar did not restore the lane area.");
            var id = view.Document.Fruits[0].Id;
            Check(view.SelectedObjectIds.Contains(id) && view.CurrentDifficultyName == "Lane 3", "Activation lost the lane selection.");
            CheckTimelines(3);
            var second = notes[^2];
            view.PointerDown(second.X, second.Y, 0, false, true);
            view.PointerUp(second.X, second.Y, 0);
            Check(view.SelectedObjectIds.Count == 2, "Ctrl-click did not extend the selection.");
            view.PointerDown(second.X, second.Y, 0, false, true);
            view.PointerUp(second.X, second.Y, 0);
            Check(view.SelectedObjectIds.SequenceEqual([id]), "Ctrl-click did not remove the selected object.");
            view.PointerDown(second.X - 23, second.Y - 6, 0, false, false);
            view.PointerMove(fruit.X + 16, fruit.Y + 20, false, false);
            view.PointerUp(fruit.X + 16, fruit.Y + 20, 0);
            Check(view.SelectedObjectIds.Count == 2, "Box selection missed a note.");
            ui.Click(fruit.X, fruit.Y);
            ui.Key('C', true);
            Check(view.CanCopySelection && !string.IsNullOrEmpty(view.ObjectClipboardText) && view.CanPasteSelection, "Clipboard unavailable.");
            int selected = view.SelectedObjectIds.Count;
            ui.Key('X', true);
            Check(view.Document.Fruits.Count == 2 - selected && view.IsDirty, $"Cut missed the active difficulty ({selected}, {view.Document.Fruits.Count}).");
            ui.Key('Z', true);
            Check(!view.IsDirty, "Cut was not undoable.");
            view.PointerDown(fruit.X, fruit.Y, 0, false, false);
            view.PointerMove(fruit.X + 24, fruit.Y, false, false);
            view.PointerUp(fruit.X + 24, fruit.Y, 0);
            ui.Paint();
            double movedX = view.Document.Fruits[0].X;
            Check(movedX != 256 && view.IsDirty, "Dragging a fruit did not edit the active difficulty.");
            Activate(0);
            Check(view.CurrentDifficultyName == "Lane 0" && !view.DiscardConfirmationVisible && InCanvas("* Lane 3"),
                "Switching away from an edited lane interrupted editing.");
            Activate(3);
            Check(view.Document.Fruits[0].X == movedX, "Switching lost the active edit.");
            ui.Key('Z', true);
            Check(!view.IsDirty, "Undo did not target the active lane.");
            ui.Key('Y', true);
            Check(view.Document.Fruits[0].X == movedX, "Redo did not target the active lane.");
            ui.Key('Z', true);
            CheckTransfers();
            ClickCanvas("2");
            Wait(() => !view.MediaNeedsRedraw);
            Check(InCanvas("Lane 3") && !InCanvas("Lane 0") && !InCanvas("Lane 1"), "Reducing lanes removed the active map.");
            ClickCanvas("Lane 2");
            ClickCanvas("Lane 4");
            Wait(() => InCanvas("Lane 4") && !view.MediaNeedsRedraw);
            Check(view.CurrentDifficultyName == "Lane 3", "Changing a reference took focus.");
            int audioSwitches = 0;
            view.RequestDifficultyChanged = () => audioSwitches++;
            view.UpdateTransport(0, 30000, true, false, false, null, view.Document.AudioPath);
            view.UpdateTransport(400, 30000, true, true, false, null, view.Document.AudioPath);
            var scheduled = new List<string>();
            view.HitsoundLookaheadMs = 300;
            view.RequestScheduleHitsound = (sound, time) => { if (time == 600) scheduled.Add(sound.Name); };
            Activate(0);
            CheckTimelines(4);
            CheckAr("2.58");
            Check(scheduled.Contains("hitclap") && !scheduled.Contains("hitfinish"), $"Unexpected sounds at 600ms on {view.CurrentDifficultyName} from {view.PlayheadMs}ms: {string.Join(", ", scheduled)}");
            Check(view.CurrentDifficultyName == "Lane 4" && audioSwitches == 0 && view.AudioPlaying, "Shared audio was reloaded.");
            view.UpdateTransport(400, 30000, true, false, false, null, view.Document.AudioPath);
            Wait(() => !view.LibraryOpening);
            var primary = view.Document;
            double localZoom = view.ObjectTimelinePixelsPerMs;
            ui.ClickText("Compare sections");
            Check(Frames().Length == 2 && Has("A  00:00:400") && Has("B  00:00:000"), "Section positions were not initialized.");
            ui.Key('A', true);
            ui.Key('X', true);
            Check(!LaneDots(1).Any() && view.IsDirty, "The inactive section displayed stale notes after a cut.");
            var cutConversion = view.Conversion;
            var sections = Frames();
            float SectionX(int i) => sections[i].X + sections[i].Width / 2;
            view.Wheel(SectionX(1), plot.Bottom - 35, -120, false);
            ui.Paint();
            Check(view.PlayheadMs == 125 && Has("A  00:00:400") && Has("B  00:00:125") && view.IsDirty,
                "The first scroll did not move section B independently.");
            view.Wheel(SectionX(1), plot.Bottom - 35, -120, false);
            Check(view.PlayheadMs == 250, "Continuous scrolling reset B.");
            ui.Click(SectionX(0), plot.Bottom - 35);
            Check(view.PlayheadMs == 400 && Has("B  00:00:250"), "Clicking A changed B's position.");
            view.Wheel(SectionX(1), plot.Bottom - 35, 240, false);
            Check(view.PlayheadMs == 0 && audioSwitches == 0 && ReferenceEquals(primary, view.Document)
                && ReferenceEquals(cutConversion, view.Conversion) && !view.DiscardConfirmationVisible, "Section activation reloaded the difficulty.");
            view.UpdateTransport(1250, 30000, true, true, false, null, view.Document.AudioPath);
            ui.Click(zoom.X + zoom.Width * .8f, zoom.Y + 10);
            var sectionZoom = view.CanvasZoom;
            ui.Key('V', true);
            Check(view.Document.Fruits.Count == 2 && view.Document.Fruits.Min(f => f.TimeMs) == 1250, "Paste missed the second section.");
            Activate(0);
            Check(!view.AudioPlaying && view.PlayheadMs == 400 && view.CanvasZoom != sectionZoom && view.IsDirty
                && audioSwitches == 0 && Has("B  00:01:250"), "Section navigation or playback leaked.");
            ui.Key('Z', true);
            Check(view.Document.Fruits.Count == 0 && !LaneDots(1).Any(), "Shared undo did not refresh the second section.");
            // Undo can reveal the removed objects at 1250 ms. Park A over the original group again.
            view.UpdateTransport(400, 30000, true, true, false, null, view.Document.AudioPath);
            ui.Paint();
            Activate(1);
            Check(view.PlayheadMs == 1250 && view.CanvasZoom == sectionZoom, "Section B lost its cursor or zoom.");
            ui.Key('Z', true);
            Check(!view.IsDirty && LaneDots(0).Length == 2, $"Shared undo left {view.Document.Fruits.Count} fruits, {LaneDots(0).Length} visible in A, dirty={view.IsDirty}, head={view.PlayheadMs}, view={view.ViewStartMs}.");
            Activate(0);
            primary = view.Document;
            ui.ClickText("Compare maps");
            Check(Has("A  00:00:400") && !Has("B  00:00:000"), "Only the loaded map should show a time.");
            ui.ClickText("+ Choose from Library");
            Wait(() => Has("Apple") && Has("Pear"));
            ui.ClickText(L.Get("library.myMaps"));
            Wait(() => Has("Apple") && !Has("Pear"));
            ui.ClickText("Favourites");
            Wait(() => Has("Pear") && !Has("Apple"));
            ui.ClickText("Fruit set");
            Wait(() => Has("Apple") && !Has("Pear"));
            Wait(() => Has("Practice"));
            ui.ClickText("Practice");
            Wait(() => Has("Green") && !Has("Red") && !Has("Pear"));
            ui.ClickText("All songs");
            Wait(() => Has("Apple") && Has("Pear"));
            ui.ClickText("↑");
            Wait(() => Has("Apple") && Has("Pear"));
            Check(Label("Apple").Y > Label("Pear").Y, "Descending order was ignored.");
            ui.ClickText(L.Get("library.sortBy", L.Get("library.order.Title")));
            ui.ClickText(L.Get("library.order.Creator"));
            Wait(() => Has("Apple") && Has("Pear"));
            Check(Label("Apple").Y < Label("Pear").Y, "Creator sorting was ignored.");
            ui.ClickText(L.Get("library.groupBy", L.Get("library.group.None")));
            ui.ClickText(L.Get("library.group.Creator"));
            string group = "▸ " + L.Get("library.groupCount", "M", 1);
            Wait(() => Has(group));
            var header = Label(group);
            ui.Click(header.X + 5, header.Y + 6);
            Wait(() => Has("Apple"));
            ui.ClickText(L.Get("library.groupBy", L.Get("library.group.Creator")));
            ui.ClickText(L.Get("library.group.None"));
            ui.Type("Pear"); ui.Paint();
            Wait(() => Has("Pear") && !Has("Apple"));
            ui.Key('A', true);
            view.PasteFieldText("红苹果", view.ActiveTextInputField);
            Wait(() => Has("Apple") && Has("Green") && !Has("Pear"));
            ui.ClickText("Green");
            ui.ClickText(L.Get("multiview.load"));
            Wait(() => Has("Green") && Has(L.Get("multiview.replace")));
            Check(ReferenceEquals(primary, view.Document) && view.DifficultyCount == 5, "Library selection replaced the open map.");
            Check(Has("A  00:00:400") && Has("B  00:00:000"), "Loading B did not show both map positions.");
            tab = view.DifficultyTabBounds(0);
            Activate(1);
            Wait(() => !view.LibraryOpening && !view.CurrentStarRatingRefreshing);
            Check(!ui.Canvas.Lines.Any(l => l.Color == 0xCA4104) && !Has("B · Green") && view.DifficultyTabBounds(0) == tab
                && view.PreviewStarRating == view.CurrentStarRating, "The external view retained local timeline or difficulty data.");
            Check(view.CurrentDifficultyName == "Green" && view.Document.Fruits.Single().X == 210
                && view.PlayheadMs == 0 && audioSwitches == 1, "B did not start at its own position.");
            Check(!view.CurrentStarRatingFailed && view.CaptureProject().Difficulties.Count == 5, "External map leaked into project data.");
            var pair = Frames();
            ui.Click(scaleLock.X + 6, scaleLock.Y + 6);
            ui.Click(horizontal.X + horizontal.Width * .02f / 1.9f, horizontal.Y + 6);
            var narrowed = Frames();
            Check(narrowed[0].Width == pair[0].Width && narrowed[1].Width < pair[1].Width
                && Math.Abs(narrowed[0].X + narrowed[1].Right - plot.X - plot.Right) < .01,
                "Scaling B changed A's width or moved the pair off centre.");
            ui.Click(horizontal.X + horizontal.Width * (.56f * .9f / 1.9f), horizontal.Y + 6);
            ui.Click(scaleLock.X + 6, scaleLock.Y + 6);
            view.UpdateTransport(0, 30000, true, false, false, null, view.Document.AudioPath);
            view.UpdateTransport(850, 30000, true, true, false, null, view.Document.AudioPath);
            ui.Paint();
            Check(Has("A  00:00:400") && Has("B  00:00:850"), "Playback in B should update only its own time.");
            view.UpdateTransport(850, 30000, true, false, false, null, view.Document.AudioPath);
            ui.Paint();
            ui.Key('A', true);
            ui.Key(46);
            view.Wheel(upper.X + 60, upper.Y + 20, 120, false, alt: true);
            ui.Paint();
            double externalZoom = view.ObjectTimelinePixelsPerMs;
            Check(externalZoom > localZoom, "B timeline zoom did not change.");
            Check(view.Document.Fruits.Count == 0 && view.IsDirty, "Delete missed B.");
            var sourceBytes = File.ReadAllBytes(green);
            File.AppendAllText(green, "\n");
            ui.Key(27);
            CheckExit(1);
            ui.ClickText(L.Get("multiview.saveAll"));
            Wait(() => view.ErrorVisible);
            Check(view.CurrentDifficultyName == "Green" && view.Document.Fruits.Count == 0 && view.IsDirty,
                "A failed save switched lanes or lost the edit.");
            File.WriteAllBytes(green, sourceBytes);
            ui.Key(27);
            ui.Key('S', true);
            Wait(() => !view.MediaNeedsRedraw);
            Activate(0);
            Wait(() => view.CurrentDifficultyName == "Lane 4" && !view.LibraryOpening);
            Check(view.PlayheadMs == 400 && view.ObjectTimelinePixelsPerMs == localZoom && primary.Fruits.Count == 2 && !view.IsDirty, "Editing or playing B changed A.");
            view.UpdateTransport(0, 30000, true, false, false, null, view.Document.AudioPath);
            view.UpdateTransport(700, 30000, true, true, false, null, view.Document.AudioPath);
            ui.Paint();
            Activate(1);
            Check(view.PlayheadMs == 850 && view.ObjectTimelinePixelsPerMs == externalZoom && view.Document.Fruits.Count == 0, "B lost its playhead or edit.");
            float inactiveX = Frames()[0].X + 20;
            view.Wheel(inactiveX, plot.Bottom - 30, -120, false);
            Check(view.CurrentDifficultyName == "Lane 4" && view.PlayheadMs == 750 && primary.Fruits.Count == 2,
                "Scroll did not activate A at its own next snap.");
            view.UpdateTransport(0, 30000, true, false, false, null, view.Document.AudioPath);
            Wait(() => !view.LibraryOpening);
            Check(view.PlayheadMs == 750, "Loading audio reset the scroll position.");
            Check(Has("A  00:00:750") && Has("B  00:00:850"), "Scrolling back in A lost one of the map times.");
            view.Wheel(Frames()[1].X + 20, plot.Bottom - 30, -120, false);
            Wait(() => !view.LibraryOpening);
            Check(view.CurrentDifficultyName == "Green" && view.PlayheadMs > 850 && view.Document.Fruits.Count == 0,
                "Scroll did not restore and advance B.");
            ui.Key('Z', true);
            Check(view.Document.Fruits.Count == 1 && view.IsDirty, "Undo failed after switching back to B.");
            ui.Key(27);
            CheckExit(1);
            ui.ClickText(L.Get("mac.cancel"));
            Check(view.MultiviewVisible && view.IsDirty, "Cancel dropped B.");
            ui.Key('Y', true);
            Check(!view.IsDirty && !view.ErrorVisible && view.MultiviewVisible, "Redo did not restore the saved B difficulty.");
            var saved = new LibraryDatabase(workspace, songs).ProjectForSource(Path.GetDirectoryName(green)!);
            Check(saved is not null && WorkspaceProject.Open(saved).Project.Difficulties.Single(d => d.Name == "Green").Document.Fruits.Count == 0
                && OsuBeatmapReader.ReadFile(green).Fruits.Count == 1, "B was not saved to its own workspace.");
            double beforeDropdown = view.PlayheadMs;
            var reference = ui.Canvas.Texts.Last(t => t.Value == "Green");
            ui.Click(reference.X + 3, reference.Y + 4);
            ui.ClickText("Red");
            Wait(() => view.CurrentDifficultyName == "Red" && !view.LibraryOpening);
            Check(view.Document.Fruits.Single().X == 120, "The external dropdown did not change the selected difficulty.");
            Check(view.PlayheadMs == beforeDropdown, $"Changing a difficulty moved B from {beforeDropdown} to {view.PlayheadMs}.");
            ui.Key('F');
            ui.ClickMap(1000, 328);
            Check(view.Document.Fruits.Count == 2 && primary.Fruits.Count == 2, "Fruit placement did not target B.");
            ui.Click(inactiveX, plot.Bottom - 22);
            ui.Key(9, true, true);
            Wait(() => !view.LibraryOpening);
            Check(view.CurrentDifficultyName == "Lane 4" && view.PlayheadMs == 750 && primary.Fruits.Count == 2
                && !view.DiscardConfirmationVisible && view.IsDirty, "Clicking A lost B or edited A.");
            Activate(1);
            ClickCanvas("* Red");
            ui.ClickText("Green");
            Wait(() => view.CurrentDifficultyName == "Green" && !view.LibraryOpening || view.ErrorVisible);
            Check(!view.ErrorVisible && view.Document.Fruits.Count == 0, "B reopened a stale library file.");
            Check(WorkspaceProject.Open(saved!).Project.Difficulties.Single(d => d.Name == "Red").Document.Fruits.Count == 1,
                "Changing B saved an edit without confirmation.");
            ClickCanvas("Green");
            ui.ClickText("Red");
            Wait(() => view.CurrentDifficultyName == "Red" && !view.LibraryOpening);
            Check(view.Document.Fruits.Count == 2 && view.IsDirty, "The hidden external edit was lost.");
            ClickCanvas("* Red");
            ui.ClickText("Green");
            Wait(() => view.CurrentDifficultyName == "Green" && !view.LibraryOpening);
            ui.ClickText("Same mapset");
            Wait(() => !view.LibraryOpening);
            Check(ReferenceEquals(view.Document, primary) && view.PlayheadMs == 750 && view.IsDirty, "Mode change lost A or the hidden edit.");
            ui.ClickText("Compare maps");
            ui.Key('1');
            ui.Key('A', true);
            ui.Key('X', true);
            Check(view.Document.Fruits.Count == 0 && InCanvas("Green") && InCanvas("* Lane 4"), "Editing A affected B.");
            Activate(1);
            ui.Key('V', true);
            Check(view.Document.Fruits.Count == 2 && primary.Fruits.Count == 0, "Cross-map cut/paste failed.");
            ui.Key(27);
            CheckExit(3);
            Choose(0, false);
            ui.ClickText(L.Get("mac.cancel"));
            Check(view.MultiviewVisible && view.Document.Fruits.Count == 2 && primary.Fruits.Count == 0, "Cancel discarded an edit.");
            ui.Key(27);
            CheckExit(3);
            Choose(0, false); Choose(1, true); Choose(2, false);
            ui.ClickText(L.Get("library.apply"));
            Wait(() => !view.MultiviewVisible || view.ErrorVisible);
            ui.PaintUntilReady();
            var external = WorkspaceProject.Open(saved!).Project;
            Check(external.Difficulties.Single(d => d.Name == "Green").Document.Fruits.Count == 0
                && external.Difficulties.Single(d => d.Name == "Red").Document.Fruits.Count == 2,
                "The external workspace did not match the per-difficulty choices.");
            Check(!view.MultiviewVisible && view.PlayheadMs == 750
                && view.CurrentDifficultyName == "Lane 4", "Exit from B did not restore the local difficulty and position.");
            Check(!view.IsDirty && original.Difficulties.Zip(view.CaptureProject().Difficulties)
                .All(pair => pair.First.Document.ContentEquals(pair.Second.Document)), "Editing B changed the open project.");

            view.LoadProject(original);
            ui.PaintUntilReady();
            view.ChangeAudioPath(Path.Combine(root, "pending.ogg"));
            Check(view.SwitchDifficulty(1), "Could not prepare an inactive edit.");
            ui.PaintUntilReady();
            selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            Wait(() => !view.MediaNeedsRedraw);
            ui.Key('A', true);
            ui.Key(46);
            ClickCanvas("* Lane 1");
            ClickCanvas("Lane 3");
            Wait(() => view.CurrentDifficultyName == "Lane 3" && !view.LibraryOpening);
            ui.Key(27);
            CheckExit(2);
            Choose(0, false); Choose(1, true);
            ui.ClickText(L.Get("library.apply"));
            Wait(() => !view.MultiviewVisible);
            var local = WorkspaceProject.Open(view.WorkspaceSession!.Directory).Project;
            Check(local.Difficulties[1].Document.Fruits.Count == 0
                && local.Difficulties[0].Document.AudioPath == original.Difficulties[0].Document.AudioPath
                && view.CaptureProject().Difficulties[0].Document.AudioPath == original.Difficulties[0].Document.AudioPath && !view.IsDirty,
                "Saving a hidden difficulty included an unselected edit.");

            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            Wait(() => !view.MediaNeedsRedraw);
            var beforeDiscard = view.CaptureProject();
            ui.Key('A', true); ui.Key(46);
            Activate(0);
            ui.Key('A', true); ui.Key(46);
            ui.Key(27);
            CheckExit(2);
            Choose(0, true);
            ui.ClickText(L.Get("multiview.discardAll"));
            Wait(() => !view.MultiviewVisible);
            Check(!view.IsDirty && beforeDiscard.Difficulties.Zip(view.CaptureProject().Difficulties)
                .All(pair => pair.First.Document.ContentEquals(pair.Second.Document)), "Discard all failed to restore all local charts.");

            ui.LoadDocument(original.Difficulties[0].Document.DeepClone());
            string? initialPath = view.Document.AudioPath;
            string unsaved = Path.Combine(root, "unsaved.ogg");
            view.ChangeAudioPath(unsaved);
            ui.PaintUntilReady();
            Check(view.IsDirty, "Expected a pending edit before comparison.");
            selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            Check(view.MultiviewVisible && Has("+ Choose from Library"), "Single-difficulty entry did not start in comparison mode.");
            ui.ClickText("+ Choose from Library");
            ui.Key(27);
            Check(view.MultiviewVisible && !view.IsEditingText, "Closing the picker closed multiview.");
            ui.Key('Z', true);
            Check(!view.IsDirty && view.Document.AudioPath == initialPath, "The local undo stack was unavailable.");
            ui.Key('Y', true);
            view.LibrarySettings.LazerEditing = true;
            ui.Paint();
            ui.ClickText("Compare sections");
            var pairLazer = Frames();
            view.Wheel(pairLazer[0].X + 10, plot.Bottom - 35, -60, false);
            view.Wheel(pairLazer[1].X + 10, plot.Bottom - 35, -60, false);
            Check(view.PlayheadMs == 0, "A partial Lazer wheel step leaked across sections.");
            view.Wheel(pairLazer[1].X + 10, plot.Bottom - 35, -60, false);
            Check(view.PlayheadMs == 125, "Lazer scrolling did not accumulate on the new side.");
            ui.Paint();
            float lazerBefore = PlaybackY(1);
            DragLine(0, -24);
            Check(view.PlayheadMs == 0 && Math.Abs(view.LazerCatchLineY - (lazerBefore - 24)) < .01
                && Math.Abs(PlaybackY(1) - lazerBefore) < .01, "Dragging the inactive lazer line moved the other section.");
            ui.Key(27);
            CheckExit(1);
            ui.ClickText(L.Get("mac.cancel"));
            Check(view.MultiviewVisible && view.IsDirty && view.Document.AudioPath == unsaved, "Comparison changed a pending edit.");
            ui.Key('Z', true);
            ui.Key(27);
            Check(!view.IsDirty && view.Document.AudioPath == initialPath, "Comparison disturbed the undo history.");
            view.LibrarySettings.LazerEditing = false;

            var snapshot = OsuDiscussionClient.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "discussions.json")), 777);
            int loads = 0;
            view.DiscussionLoader = (_, _) => { Interlocked.Increment(ref loads); return Task.FromResult(snapshot); };
            view.LoadProject(DiscussionTests.Project());
            view.ShowDiscussionPanel();
            Wait(() => view.DiscussionSnapshot is not null && !view.LibraryOpening);
            selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            view.ShowDiscussionPanel();
            ui.Paint();
            Check(view.MultiviewVisible && view.DiscussionSnapshot is null && !view.DiscussionNeedsRedraw
                && view.DiscussionReferenceHits.Count == 0 && view.DiscussionMarkerHits.Count == 0
                && view.CanvasDiscussionToggleBounds.Width == 0 && view.BrowserUrl is null, "Discussion remained available in multiview.");
            Activate(1);
            Check(loads == 1, "A multiview switch started another discussion load.");
            ui.Key(27);
            Wait(() => view.DiscussionSnapshot is not null);
            Check(view.CanvasDiscussionToggleBounds.Width > 0, "The Discussion panel was not restored.");
            view.StopDiscussions();

            CheckBeatTransfers();
            CheckMapTransfers();
            var linked = WorkspaceProject.Open(saved!);
            view.LoadWorkspace(linked, initialDifficultyId: linked.Project.Difficulties.Single(d => d.Name == "Red").Id);
            ui.PaintUntilReady();
            selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            Wait(() => !view.MediaNeedsRedraw);
            ui.Key('A', true);
            ui.Key('X', true);
            int other = Frames()[0].Contains(Label("Active").X, Label("Active").Y) ? 1 : 0;
            Activate(other);
            ui.Key('V', true);
            Check(view.CurrentDifficultyName == "Green" && view.Document.Fruits.Count == 2, "Linked paste missed Green.");
            ui.ClickText("Compare maps");
            ui.ClickText("+ Choose from Library");
            ui.Type("Pear"); ui.Paint();
            Wait(() => Has("Gold") && Has("Silver"));
            ui.ClickText("Gold");
            ui.ClickText(L.Get("multiview.load"));
            Wait(() => InCanvas("Gold") && !view.MediaNeedsRedraw);
            Activate(1);
            ui.Key('V', true);
            Check(view.Document.Fruits.Count == 3, "A clipboard selection did not survive loading a Library map.");
            ClickCanvas("* Gold");
            ui.ClickText("Silver");
            Wait(() => view.CurrentDifficultyName == "Silver" && !view.LibraryOpening);
            ui.Key('A', true);
            ui.Key(46);
            view.ShowLibrary();
            ui.Paint();
            CheckExit(4);
            ui.ClickText(L.Get("multiview.saveAll"));
            Wait(() => view.LibraryVisible || view.ErrorVisible || !view.MultiviewVisible && view.DiscardConfirmationVisible);
            var pear = new LibraryDatabase(workspace, songs).ProjectForSource(Path.Combine(songs, "Pear"));
            var appleDiffs = WorkspaceProject.Open(saved!).Project.Difficulties;
            Check(view.LibraryVisible && !view.DiscardConfirmationVisible && !view.ErrorVisible && !view.MultiviewVisible
                && appleDiffs.Single(d => d.Name == "Red").Document.Fruits.Count == 0
                && appleDiffs.Single(d => d.Name == "Green").Document.Fruits.Count == 2
                && pear is not null && WorkspaceProject.Open(pear).Project.Difficulties.All(d => d.Document.Fruits.Count == (d.Name == "Gold" ? 3 : 0))
                && OsuBeatmapReader.ReadFile(Path.Combine(songs, "Pear", "Silver.osu")).Fruits.Count == 1,
                "Save all did not return directly to the Library with both workspaces saved.");
        }
        finally
        {
            L.SetLanguage(language);
            view.StopFileMonitoring();
            try { Directory.Delete(root, true); } catch (IOException) { }
        }

        void Write(string title, string name, string creator, string unicode, int x)
        {
            var folder = Directory.CreateDirectory(Path.Combine(songs, title));
            File.WriteAllText(Path.Combine(folder.FullName, name + ".osu"),
                $"osu file format v14\n[General]\nMode:2\n[Metadata]\nTitle:{title}\nTitleUnicode:{unicode}\nArtist:Test\nCreator:{creator}\nVersion:{name}\n[Difficulty]\nCircleSize:4\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n{x},192,400,1,0,0:0:0:0:\n");
        }
        Rect[] Frames()
        {
            var plot = view.CanvasPlotBounds;
            return ui.Canvas.Outlines.Select(o => o.Bounds)
                .Where(r => r.Y > plot.Y && r.Height > plot.Height / 2 && Math.Abs(r.Bottom - plot.Bottom) < .01)
                .OrderBy(r => r.X).ToArray();
        }
        void CheckUniformZoom(int count)
        {
            var zoom = view.ZoomSliderBounds;
            var before = Frames();
            float width = ui.Plot.Width;
            double scale = view.CanvasZoom;
            ui.Click(zoom.X + zoom.Width * .02f / .9f, zoom.Y + 10);
            CheckContracted(count, before);
            Check(Math.Abs(ui.Plot.Width / width - view.CanvasZoom / scale) < .001, "Horizontal zoom was applied twice.");
            ui.Click(zoom.X + zoom.Width * .56f, zoom.Y + 10);
        }
        void CheckContracted(int count, Rect[] before)
        {
            var plot = view.CanvasPlotBounds;
            var frames = Frames();
            Check(frames.Length == count && before.Length == count && frames[0].X > before[0].X
                && Math.Abs(frames[0].X + frames[^1].Right - plot.X - plot.Right) < .01, $"Expected {count} centred frames.");
            for (int i = 0; i < count; i++)
            {
                var frame = frames[i];
                var button = view.MultiviewActivationBounds(i);
                Check(frame.Width < before[i].Width && button.X >= frame.X && button.Right <= frame.Right
                    && (i == 0 || Math.Abs(frame.X - frames[i - 1].Right - 5) < .01), "Lane header or spacing did not follow zoom.");
                var vertical = ui.Canvas.Lines.Where(l => l.X1 == l.X2 && frame.Contains(l.X1, l.Y1)
                    && l.Y2 - l.Y1 > frame.Height / 2).ToArray();
                float left = vertical.Min(l => l.X1), right = vertical.Max(l => l.X1);
                var beats = ui.Canvas.Lines.Where(l => l.Y1 == l.Y2 && frame.Contains(l.X1, l.Y1)
                    && l.Opacity is .35f or .65f).ToArray();
                Check(beats.Length > 0 && beats.All(l => Math.Abs(l.X1 - left) < .01 && Math.Abs(l.X2 - right) < .01),
                    $"Beat lines did not stop at the grid edges in column {i + 1}.");
            }
        }
        int MovementLines() => ui.Canvas.Lines.Count(l => l.Width == 4 && l.Opacity == .65f && view.CanvasPlotBounds.Contains(l.X1, l.Y1));
        bool InCanvas(string value) => ui.Canvas.Texts.Any(t => t.Value == value && t.Y > view.ObjectTimelineBounds.Bottom);
        void ClickCanvas(string value)
        {
            var label = ui.Canvas.Texts.Last(t => t.Value == value && t.Y > view.ObjectTimelineBounds.Bottom
                && (value is not ("2" or "3" or "4") || t.Y < view.CanvasPlotBounds.Y + 24));
            ui.Click(label.X + 3, label.Y + 5);
        }
        void CheckAr(string ar)
        {
            Check(Has(L.Get("multiview.referenceAr", ar)) || Has("AR " + ar),
                $"Expected reference AR {ar} at {view.CanvasTimeZoom}, found " + string.Join(", ", ui.Canvas.Texts.Where(t => t.Value.Contains("AR")).Select(t => t.Value)));
        }
        RecordingCanvas.Dot[] LaneDots(int lane, float opacity = 1)
        {
            var frame = Frames()[lane];
            return ui.Canvas.Circles.Where(d => d.Filled && d.Radius > 4 && frame.Contains(d.X, d.Y) && d.Opacity == opacity).ToArray();
        }
        float PlaybackY(int i)
        {
            var frame = Frames()[i];
            return ui.Canvas.Lines.Single(l => l.Y1 == l.Y2 && Math.Abs(l.X1 - frame.X - 2) < .01
                && Math.Abs(l.X2 - frame.Right + 2) < .01 && l.Width is 1.5f or 2.5f).Y1;
        }
        void DragLine(int i, float distance, bool cancel = false)
        {
            var frame = Frames()[i];
            float x = frame.X + frame.Width * .59f, y = PlaybackY(i) + 3;
            view.PointerMove(x, y, false, false);
            ui.Paint();
            Check(ui.Canvas.Lines.Any(l => l.Color == 0xFFF0A6u && l.Width == 2.5f && frame.Contains(l.X1, l.Y1)),
                "The middle of the playback line did not highlight.");
            view.PointerDown(x, y, 0, false, false);
            Check(view.WantsCapture, "Playback line missed the first press.");
            view.PointerMove(x, y + distance, false, false);
            ui.Paint();
            Check(Math.Abs(PlaybackY(i) - (y - 3 + distance)) < .01, "Line did not follow the pointer with its grab offset.");
            if (cancel) ui.Key(27);
            view.PointerUp(x, y + distance, 0);
            ui.Paint();
            Check(!view.WantsCapture, "Playback line did not release the pointer.");
        }
        void CheckIndependentTimelines()
        {
            var frames = Frames();
            var syncedButton = view.MultiviewActivationBounds(0);
            bool ShowsTime(int lane, string time) => ui.Canvas.Texts.Any(label =>
                frames[lane].Contains(label.X, label.Y) && label.Y < view.MultiviewActivationBounds(lane).Y
                && label.Value.EndsWith(time, StringComparison.Ordinal));
            float y = PlaybackY(0);
            DragLine(0, -30, cancel: true);
            Check(Math.Abs(PlaybackY(0) - y) < .01 && view.MultiviewVisible, "Escape did not restore the line.");
            ui.ClickText(L.Get("multiview.syncTimelines"));
            for (int i = 1; i < frames.Length; i++)
            {
                view.Wheel(frames[i].X + 10, frames[i].Bottom - 40, -120 * i, false);
                ui.Paint();
                Check(view.PlayheadMs == 125 * i, "Wheel used another lane's position.");
            }
            for (int i = 0; i < frames.Length; i++)
            {
                Activate(i);
                Check(view.PlayheadMs == 125 * i, "A parked lane lost its position.");
                Check(ShowsTime(0, "00:00:000") && ShowsTime(1, "00:00:125")
                    && ShowsTime(2, "00:00:250") && ShowsTime(3, "00:00:375"),
                    "Each difficulty should display its own time above its controls.");
            }
            DragLine(1, -36);
            Check(view.CurrentDifficultyName == "Lane 1" && view.PlayheadMs == 125 && Math.Abs(PlaybackY(3) - y) < .01,
                "Dragging an inactive line moved another timeline.");
            Activate(2);
            Check(Math.Abs(PlaybackY(1) - (y - 36)) < .01 && view.PlayheadMs == 250, "Switching lost a parked line.");
            var note = LaneDots(2).MaxBy(d => d.X);
            view.PointerDoubleClick(note.X, note.Y, false, false);
            ui.Paint();
            Check(view.PlayheadMs == 400 && ShowsTime(2, "00:00:400") && ShowsTime(1, "00:00:125"),
                "Double-click did not update just the active lane's time.");
            ui.Click(frames[2].X + 8, frames[2].Bottom - 12);
            Activate(0);
            note = LaneDots(2).MaxBy(d => d.X);
            Check(Math.Abs(note.Y - PlaybackY(2)) < .01, "The note should overlap the parked line.");
            ui.Click(note.X, note.Y);
            Check(view.CurrentDifficultyName == "Lane 2" && view.SelectedObjectIds.Contains(view.Document.Fruits[0].Id),
                "The inactive playback line intercepted a note.");
            ui.ClickText(L.Get("multiview.syncTimelines"));
            Activate(0);
            Check(view.PlayheadMs == 400 && Math.Abs(PlaybackY(1) - y) < .01, "Resync did not follow the active lane.");
            Check(view.MultiviewActivationBounds(0) == syncedButton && !ShowsTime(2, "00:00:400"),
                "Resync did not restore the shared header layout.");
            DragLine(1, -24);
            Check(Math.Abs(PlaybackY(3) - (y - 24)) < .01, "Synchronized playback lines did not move together.");
            DragLine(0, 24);
            ui.Key(36);
            Check(!view.IsDirty && view.CurrentDifficultyName == "Lane 0", "Timeline navigation edited a difficulty.");
        }
        void CheckBeatTransfers()
        {
            var source = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[Metadata]\nVersion:Source\n[Difficulty]\nSliderMultiplier:1\nSliderTickRate:1\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,192,250,1,0\n160,192,500,2,2,L|220:192,2,60,2|4|8,1:2|2:3|3:4,2:3:4:70:clap.wav\n");
            var target = new MapDocument { DurationMs = 30000, IsDemo = false };
            SongSetup.Set(target, "Metadata", "Version", "Target");
            target.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 400 });
            source.TimingPoints.Add(new() { TimeMs = 1500, BeatLengthMs = 750 });
            source.DurationMs = 30000;
            view.LoadProject(BeatmapProject.FromDocuments([source, target]));
            ui.PaintUntilReady();
            var selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            Wait(() => !view.MediaNeedsRedraw);
            ui.Key('A', true);
            var before = view.Document.DeepClone();
            int from = Frames()[0].Contains(Label("Active").X, Label("Active").Y) ? 0 : 1;
            Check(before.ImportedSliders.Count == 1 && LaneDots(from).Length > 0, "The source Legacy Slider was not visible.");
            var fruit = LaneDots(from).MinBy(p => p.X);
            var frame = Frames()[1 - from];
            float x = frame.X + frame.Width * .4537f, y = fruit.Y - 48;
            view.PointerDown(fruit.X, fruit.Y, 0, false, false);
            view.PointerMove(x, y, false, false);
            ui.Paint();
            var preview = LaneDots(1 - from, .5f);
            double TimeAt(float y) => view.ViewStartMs + (view.CanvasPlotBounds.Bottom - y) / view.PixelsPerMs;
            var ghosts = preview.Where(p => p.Radius == fruit.Radius).Select(p => (p.X, Time: TimeAt(p.Y))).ToArray();
            Check(ghosts.Length == 4 && !view.IsDirty && before.ContentEquals(view.Document), "Legacy preview edited its source or lost a repeat.");
            view.PointerUp(x, y, 0);
            Wait(() => !view.LibraryOpening && !view.PatternGalleryNeedsRedraw);
            Check(view.Document.Tracks.Count == 0 && view.Document.ImportedSliders.Count == 1 && view.Document.Fruits.Count == 1,
                "Legacy drag did not preserve the copied slider type: " + view.StatusMessage);
            var copy = view.Document.ImportedSliders.Single();
            var first = view.Document.Fruits.Single();
            Check(copy.Id != before.ImportedSliders.Single().Id && copy.SpanCount == 2
                && copy.OriginalLine!.EndsWith(",2|4|8,1:2|2:3|3:4,2:3:4:70:clap.wav", StringComparison.Ordinal)
                && Math.Abs(first.TimeMs % 100) < .001 && Math.Abs(copy.TimeMs - first.TimeMs - 200) < .001
                && Math.Abs(ImportedSliderConverter.DurationMs(view.Document, copy) - 480) < .001
                && Math.Abs(copy.X - first.X - 48) <= .5 && Math.Abs(copy.ControlPoints[^1].X - first.X - 96) <= .5,
                "The copied pattern did not adapt its beats and horizontal spacing to the target tempo.");
            // Activating the target changes the vertical scale to its AR.
            Check(ghosts.All(p => LaneDots(1 - from).Any(d => Math.Abs(p.X - d.X) < .6 && Math.Abs(p.Time - TimeAt(d.Y)) < 1)),
                "Retimed ghosts did not match the inserted fruits.");
            Check(OsuBeatmapWriter.Serialize(view.Document).ObjectSequenceMatches && before.ContentEquals(view.CaptureProject().Difficulties[0].Document),
                "Legacy drag changed the original or produced an invalid export.");

            ui.Key('A', true);
            var inserted = view.Document.DeepClone();
            var head = LaneDots(1 - from).MinBy(p => p.X);
            float movedX = head.X + 57.625f * view.PlayfieldBounds.Width / 512;
            view.PointerDown(head.X, head.Y, 0, false, false);
            view.PointerMove(movedX, head.Y, false, false);
            ui.Paint();
            Check(view.Document.ImportedSliders.Single().X == copy.X + 58
                && view.Document.Fruits.Single().X == inserted.Fruits.Single().X + 58,
                "The transferred Legacy slider and fruit must preview the same integer movement.");
            view.PointerUp(movedX, head.Y, 0);
            ui.Paint();
            var moved = view.Document.DeepClone();
            Check(moved.ImportedSliders.Single().X == copy.X + 58 && moved.Tracks.Count == 0
                && OsuBeatmapWriter.Serialize(moved).ObjectSequenceMatches, "Moving a transferred Legacy slider failed: " + view.StatusMessage);
            ui.Key('Z', true);
            Check(inserted.ContentEquals(view.Document), "Undo did not restore the transferred selection.");
            ui.Key('Y', true);
            Check(moved.ContentEquals(view.Document), "Redo did not restore the Legacy slider movement.");
            ui.Key('Z', true);
            ui.Key('Z', true);
            Check(!view.IsDirty && view.Document.ImportedSliders.Count == 0 && view.Document.Fruits.Count == 0, "Drag copy required another undo.");
            Activate(from);
            view.UpdateTransport(0, 30000, true, true, false, null, view.Document.AudioPath);
            ui.Paint();
            ui.ClickText("Compare sections");
            Activate(1);
            view.UpdateTransport(2250, 30000, true, true, false, null, view.Document.AudioPath);
            ui.Paint();
            Activate(0);
            ui.Key('A', true);
            var middle = LaneDots(0).MaxBy(p => p.X);
            frame = Frames()[1];
            x = frame.X + frame.Width / 2;
            view.PointerDown(middle.X, middle.Y, 0, false, false);
            view.PointerMove(x, middle.Y, false, false);
            ui.Paint();
            Check(Math.Abs(LaneDots(1, .5f).Max(p => p.X) - x) < 1, "The grabbed repeat drifted from the pointer.");
            view.PointerUp(x, middle.Y, 0);
            Wait(() => !view.PatternGalleryNeedsRedraw);
            Check(view.Document.ImportedSliders.Count == 2 && view.Document.Tracks.Count == 0
                && view.Document.ImportedSliders.Any(s => s.Id == before.ImportedSliders.Single().Id), "Section drag did not retain both Legacy sliders.");
            var later = view.Document.Fruits.MaxBy(f => f.TimeMs)!;
            var repeated = view.Document.ImportedSliders.MaxBy(s => s.TimeMs)!;
            double repeatTime = repeated.TimeMs + ImportedSliderConverter.DurationMs(view.Document, repeated) / repeated.SpanCount;
            Check(later.TimeMs >= 1500 && Math.Abs(repeated.TimeMs - later.TimeMs - 375) < .001
                && Math.Abs(repeated.ControlPoints[^1].X - later.X - 180) <= .5
                && Math.Abs(repeatTime - TimeAt(middle.Y)) <= 750 / 8.0 + .01,
                "Dragging to a slower section missed the target grid or the grabbed repeat.");
            ui.Key('Z', true);
            Check(!view.IsDirty && before.ContentEquals(view.Document), "Undo did not restore the shared Legacy source.");
            ui.Key(27);
        }
        void CheckMapTransfers()
        {
            var source = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[Metadata]\nVersion:Local\n[Difficulty]\nSliderMultiplier:1\nSliderTickRate:1\n[TimingPoints]\n0,300,4,1,0,100,1,0\n900,400,4,1,0,100,1,0\n2400,300,4,1,0,100,1,0\n3300,400,4,1,0,100,1,0\n[HitObjects]\n100,192,300,1,0\n160,192,600,2,0,L|210:192,1,50\n220,192,1300,1,0\n");
            source.DurationMs = 30000;
            view.LoadDocument(source);
            ui.PaintUntilReady();
            var selector = view.MappingCanvasSelectorBounds;
            ui.Click(selector.X + 5, selector.Y + 6);
            ui.ClickText("Catch (Multiview)");
            ui.ClickText("+ Choose from Library");
            ui.Type("Pear"); ui.Paint();
            Wait(() => Has("Silver"));
            ui.ClickText("Silver");
            ui.ClickText(L.Get("multiview.load"));
            Wait(() => InCanvas("Silver") && !view.MediaNeedsRedraw);
            Activate(1);
            var external = view.Document.DeepClone();
            Park(1000);
            Activate(0);
            Park(300);
            ui.Key('A', true);
            Copy(1, 300, 100);
            var copied = view.Document.Fruits.OrderBy(f => f.TimeMs).ToArray();
            Check(copied.Length == 3 && copied[1].TimeMs == 1000 && copied[2].TimeMs == 2500
                && Math.Abs(copied[2].X - copied[1].X - 200) < .001,
                "A change of tempo in the source lost the beat offsets or spacing.");
            var slider = view.Document.ImportedSliders.Single();
            Check(slider.TimeMs == 1500 && Math.Abs(ImportedSliderConverter.DurationMs(view.Document, slider) - 250) < .001
                && Math.Abs(slider.X - copied[1].X - 100) <= .5, "Expected a half-beat Legacy slider at 120 BPM.");
            Activate(0);
            Check(source.ContentEquals(view.Document), "Dragging to another map edited the source.");
            Park(2700);
            Activate(1);
            Copy(0, 1000, copied[1].X);
            var returned = view.Document.Fruits.Where(f => f.TimeMs >= 2700).OrderBy(f => f.TimeMs).ToArray();
            var back = view.Document.ImportedSliders.MaxBy(s => s.TimeMs)!;
            Check(returned.Length == 2 && returned[0].TimeMs == 2700 && returned[1].TimeMs == 3700
                && Math.Abs(returned[1].X - returned[0].X - 120) < .001 && back.TimeMs == 3000
                && Math.Abs(ImportedSliderConverter.DurationMs(view.Document, back) - 150) < .001,
                "Dragging back to 200 BPM across the target tempo change lost timing or spacing.");
            ui.Key('Z', true);
            Check(source.ContentEquals(view.Document), "Reverse drag did not undo independently.");
            Activate(1);
            ui.Key('Z', true);
            Check(external.ContentEquals(view.Document), "Forward drag did not undo independently.");
            ui.Key(27);
            Wait(() => !view.MultiviewVisible);

            void Park(double time)
            {
                view.UpdateTransport(time, 30000, true, true, false, null, view.Document.AudioPath);
                view.UpdateTransport(time, 30000, true, false, false, null, view.Document.AudioPath);
                ui.Paint();
            }
            void Copy(int destination, double time, double startX)
            {
                var start = ui.ScreenAt(time, startX);
                var frame = Frames()[destination];
                float x = frame.X + frame.Width * .32f, y = PlaybackY(destination);
                view.PointerDown(start.X, start.Y, 0, false, false);
                view.PointerMove(x, y, false, false);
                ui.Paint();
                var ghosts = LaneDots(destination, .5f);
                Check(ghosts.Length >= 2 && ghosts.Any(g => Math.Abs(g.Y - y) < 1), "Missing cross-map preview at the target beat.");
                view.PointerUp(x, y, 0);
                Wait(() => !view.LibraryOpening && !view.PatternGalleryNeedsRedraw);
                Check(view.SelectedObjectIds.Count == 3 && OsuBeatmapWriter.Serialize(view.Document).ObjectSequenceMatches
                    && !LaneDots(destination, .5f).Any(), "Cross-map drag failed: " + view.StatusMessage);
                var placed = LaneDots(destination);
                Check(ghosts.All(g => placed.Any(p => Math.Abs(g.X - p.X) < 1 && Math.Abs(g.Y - p.Y) < 1)),
                    "The cross-map preview did not match the inserted objects.");
            }
        }
        void CheckTransfers()
        {
            ui.Key('A', true);
            ui.Key('C', true);
            string clipboard = view.ObjectClipboardText;
            var source = LaneDots(3).MaxBy(n => n.X);
            var frames = Frames();
            float Centre(int i) => frames[i].X + frames[i].Width / 2;
            float y = source.Y - 65;
            void Move(float x)
            {
                view.PointerMove(x, y, false, false);
                ui.Paint();
            }
            view.PointerDown(source.X, source.Y, 0, false, false);
            Move(source.X - 6);
            Move(Centre(2));
            view.Wheel(Centre(2), y, -120, false);
            Check(LaneDots(2, .5f).Length == 2 && !view.IsDirty && view.CurrentDifficultyName == "Lane 3",
                "A drag or wheel over the preview switched the source lane.");
            Move(Centre(1));
            Check(LaneDots(1, .5f).Length == 2 && LaneDots(2, .5f).Length == 0, "Ghost remained in the previous target.");
            Move(frames[1].Right + 2);
            Check(LaneDots(1, .5f).Length == 0, "The gap retained a ghost.");
            Move(Centre(0));
            ui.Key(27);
            Check(!view.WantsCapture && !view.IsDirty && LaneDots(0, .5f).Length == 0, "Escape left a drag or edit.");
            view.PointerDown(source.X, source.Y, 0, false, false);
            Move(Centre(2));
            Move(Centre(1));
            var preview = LaneDots(1, .5f);
            view.PointerUp(Centre(1), y, 0);
            Wait(() => !view.LibraryOpening && !view.PatternGalleryNeedsRedraw);
            var project = view.CaptureProject();
            Check(view.CurrentDifficultyName == "Lane 1" && view.SelectedObjectIds.Count == 2 && view.Document.Fruits.Count == 4
                && project.Difficulties[2].Document.Fruits.Count == 2 && project.Difficulties[3].Document.Fruits.Count == 2
                && view.ObjectClipboardText == clipboard && !view.WantsCapture, "Drop edited the wrong lane or overwrote the clipboard.");
            Check(preview.Length == 2 && preview.All(p => LaneDots(1).Any(d => Math.Abs(p.X - d.X) < .01 && Math.Abs(p.Y - d.Y) < .01)),
                "Dropped positions differ from the ghost.");
            ui.Key('Z', true);
            Check(!view.IsDirty, "One undo did not remove the copied group.");
            void SelectInactiveGroup()
            {
                var original = LaneDots(3);
                float x1 = original.Min(d => d.X) - 16, x2 = original.Max(d => d.X) + 16;
                float y1 = original.Min(d => d.Y) - 16, y2 = original.Max(d => d.Y) + 16;
                view.PointerDown(x1, y1, 0, false, false);
                view.PointerMove(x2, y2, false, false);
                view.PointerUp(x2, y2, 0);
            }
            SelectInactiveGroup();
            Check(view.CurrentDifficultyName == "Lane 3" && view.CanCopySelection && view.SelectedObjectIds.Count == 2,
                "The first marquee did not activate the source and select both notes.");
            view.PointerDown(source.X, source.Y, 0, false, false);
            Move(Centre(2));
            Move(Centre(1));
            Check(LaneDots(1, .5f).Length == 2 && LaneDots(2, .5f).Length == 0, "Dragging across lanes retained a previous preview.");
            view.PointerUp(Centre(1), y, 0);
            Wait(() => !view.LibraryOpening && !view.PatternGalleryNeedsRedraw);
            Check(view.CurrentDifficultyName == "Lane 1" && view.Document.Fruits.Count == 4, "Dragging back onto the previous lane failed.");
            ui.Key('Z', true);
            SelectInactiveGroup();
            ui.Key('C', true);
            Wait(() => !view.LibraryOpening);
            Check(view.CurrentDifficultyName == "Lane 3" && view.SelectedObjectIds.Count == 2, "Copy ignored the marquee.");
            ui.Key('X', true);
            Check(view.Document.Fruits.Count == 0, "Cut missed the marquee selection.");
            Activate(0);
            ui.Key('V', true);
            Check(view.Document.Fruits.Count == 4 && view.CaptureProject().Difficulties[3].Document.Fruits.Count == 0,
                "Cut/paste between local difficulties failed.");
            ui.Key('Z', true);
            Activate(3);
            ui.Key('Z', true);
            Check(!view.IsDirty && view.Document.Fruits.Count == 2, "The source and target histories were not independent.");
        }
        void CheckExit(int count)
        {
            Check(view.DiscardConfirmationVisible && Has(L.Get("multiview.savePrompt"))
                && ui.Canvas.Texts.Count(t => t.Value == L.Get("mac.discard")) == count, $"Expected {count} unsaved difficulties.");
        }
        void Choose(int row, bool save)
        {
            var label = ui.Canvas.Texts.Where(t => t.Value == L.Get(save ? "mac.save" : "mac.discard")).ElementAt(row);
            ui.Click(label.X + 4, label.Y + 5);
        }
        void Activate(int index)
        {
            var button = view.MultiviewActivationBounds(index);
            ui.Click(button.X + button.Width / 2, button.Y + button.Height / 2);
            Wait(() => !view.LibraryOpening);
        }
        void CheckTimelines(int index)
        {
            var markers = ui.Canvas.Lines.Where(l => l.Color == 0xCA4100u + index).ToArray();
            Check(markers.Any(l => view.ObjectTimelineBounds.Contains(l.X1, l.Y1))
                && markers.Any(l => l.Y1 > view.CanvasPlotBounds.Bottom), $"Both timelines must show the bookmark for lane {index}.");
        }
        bool Has(string label) => ui.Canvas.Texts.Any(t => t.Value == label);
        RecordingCanvas.Label Label(string label) => ui.Canvas.Texts.Single(t => t.Value == label);
        void Wait(Func<bool> ready, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            var watch = Stopwatch.StartNew();
            do { ui.Paint(); if (ready()) return; Thread.Sleep(8); } while (watch.Elapsed.TotalSeconds < 10);
            throw new TimeoutException($"Multiview check at line {line}: " + string.Join(" | ", ui.Canvas.Texts.Select(t => t.Value)));
        }
    }
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
