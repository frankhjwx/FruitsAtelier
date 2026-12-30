using System.Diagnostics;
using System.Text.Json;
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
                map.Fruits.Add(new() { X = 256, TimeMs = 400 });
                map.Fruits.Add(new() { X = 110, TimeMs = 600, OriginalLine = $"110,192,600,1,{(i == 4 ? 8 : 4)},0:0:0:0:" });
                SongSetup.Set(map, "Metadata", "Version", "Lane " + i);
                OsuTimeline.AddBookmark(map, 500);
                map.BookmarkAppearances[500] = new(0xCA4100u + (uint)i);
                return map;
            }).ToArray());
            view.LoadProject(project);
            ui.PaintUntilReady();
            Wait(() => !view.StarRatingsRefreshing);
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
            Check(view.MultiviewVisible && Has("Read only"), "Entry from the canvas selector failed.");
            Wait(() => !view.MediaNeedsRedraw);
            Check(view.ObjectTimelineBounds == upper && view.TimeDisplayBounds == lower && view.CanvasPlotBounds == plot
                && view.MappingCanvasSelectorBounds == selector && view.DifficultyTabBounds(0) == tab
                && Has(L.Get("ui.file")) && Has(L.Get("ui.edit")), "Multiview changed the editor layout outside the canvas.");
            Check(InCanvas("Lane 1") && InCanvas("Lane 2") && !InCanvas("Lane 3"), "Expected three initial lanes.");
            ClickCanvas("4");
            Wait(() => InCanvas("Lane 3") && !view.MediaNeedsRedraw);
            var notes = ui.Canvas.Circles.Where(d => d.Filled && d.Radius > 4 && plot.Contains(d.X, d.Y))
                .OrderBy(d => d.X).ToArray();
            Check(notes.Length == 8, $"Expected four lanes of two fruits, got {notes.Length}.");
            var fruit = notes[^1];
            ui.Click(fruit.X, fruit.Y);
            ui.Key(9, true);
            Check(view.SelectedObjectIds.Count == 0 && view.CurrentDifficultyName == "Lane 0", "Clicking a note or Ctrl+Tab switched the active view.");
            CheckTimelines(0);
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
            Activate(3);
            Wait(() => !view.LibraryOpening);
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
            Check(view.CanCopySelection && !string.IsNullOrEmpty(view.ObjectClipboardText) && !view.CanPasteSelection && !view.CutSelection(), "Read-only clipboard boundary failed.");
            foreach (int key in new[] { 'A', 'V', 'X', 'Z', 'Y', 'S', 'D' }) ui.Key(key, true);
            ui.Key(46); ui.Key(8);
            view.PointerDown(fruit.X, fruit.Y, 0, false, false);
            view.PointerMove(fruit.X + 49, fruit.Y - 31, false, false);
            view.PointerUp(fruit.X + 49, fruit.Y - 31, 0);
            view.PointerDown(fruit.X, fruit.Y, 2, false, false);
            Check(!view.CanDropAudio && !view.CanDropBackground && !view.CanDropPatterns, "Editing drop targets remained enabled.");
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
            Check(scheduled.Contains("hitclap") && !scheduled.Contains("hitfinish"), $"Unexpected sounds at 600ms on {view.CurrentDifficultyName} from {view.PlayheadMs}ms: {string.Join(", ", scheduled)}");
            Check(view.CurrentDifficultyName == "Lane 4" && audioSwitches == 0 && view.AudioPlaying, "Shared audio was reloaded.");
            view.UpdateTransport(400, 30000, true, false, false, null, view.Document.AudioPath);
            Wait(() => !view.LibraryOpening);
            var primary = view.Document;
            ui.ClickText("Compare maps");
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
            Activate(1);
            Wait(() => !view.LibraryOpening && !view.CurrentStarRatingRefreshing);
            Check(!ui.Canvas.Lines.Any(l => l.Color == 0xCA4104) && Has("B · Green")
                && view.PreviewStarRating == view.CurrentStarRating, "The external view retained local timeline or difficulty data.");
            Check(view.CurrentDifficultyName == "Green" && view.Document.Fruits.Single().X == 210
                && view.PlayheadMs == 400 && audioSwitches == 1, "External lane failed to take over the shared transport.");
            Check(!view.CurrentStarRatingFailed && view.CaptureProject().Difficulties.Count == 5, "External map leaked into project data.");
            var reference = ui.Canvas.Texts.Last(t => t.Value == "Green");
            ui.Click(reference.X + 3, reference.Y + 4);
            ui.ClickText("Red");
            Wait(() => view.CurrentDifficultyName == "Red" && !view.LibraryOpening);
            Check(view.Document.Fruits.Single().X == 120, "The external dropdown did not change the selected difficulty.");
            ui.Click(plot.X + 22, plot.Bottom - 22);
            ui.Key(9, true, true);
            Check(view.CurrentDifficultyName == "Red", "Clicking the local canvas or Ctrl+Shift+Tab stole focus.");
            Activate(0);
            Check(ReferenceEquals(view.Document, primary), "The local activation button did not restore A.");
            Activate(1);
            Wait(() => !view.LibraryOpening);
            ui.Key(27);
            ui.PaintUntilReady();
            Check(!view.MultiviewVisible && ReferenceEquals(view.Document, primary), "Exit did not restore the local project.");
            Check(!view.IsDirty && original.Difficulties.Zip(view.CaptureProject().Difficulties)
                .All(pair => pair.First.Document.ContentEquals(pair.Second.Document)), "Read-only actions modified project content.");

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
            view.ChangeAudioPath(initialPath!);
            ui.Key(27);
            Check(!view.MultiviewVisible && view.IsDirty && view.Document.AudioPath == unsaved, "Comparison changed a pending edit.");
            ui.Key('Z', true);
            Check(!view.IsDirty && view.Document.AudioPath == initialPath, "Comparison disturbed the undo history.");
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
        bool InCanvas(string value) => ui.Canvas.Texts.Any(t => t.Value == value && t.Y > view.ObjectTimelineBounds.Bottom);
        void ClickCanvas(string value)
        {
            var label = ui.Canvas.Texts.Last(t => t.Value == value && t.Y > view.ObjectTimelineBounds.Bottom);
            ui.Click(label.X + 3, label.Y + 5);
        }
        void Activate(int index)
        {
            var button = view.MultiviewActivationBounds(index);
            ui.Click(button.X + button.Width / 2, button.Y + button.Height / 2);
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
