using FruitsAtelier.App.Editor;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class LibrarySetDeletionTests
{
    public static void Run(string root)
    {
        var settings = new LibrarySettings { Workspace = Path.Combine(root, "Deletion workspace"), Songs = Path.Combine(root, "osu", "Songs") };
        string external = Path.Combine(root, "External"), folder = Path.Combine(external, "First");
        string first = WriteMap(folder, "Rain"), second = WriteMap(folder, "Platter");
        string other = WriteMap(Path.Combine(settings.Songs, "Second"), "Rain");
        string ignored = WriteMap(folder, "Mania", 3);
        string nested = WriteMap(Path.Combine(folder, "Nested"), "Cup");
        string audio = Path.Combine(folder, "audio.mp3");
        File.WriteAllBytes(audio, [1, 2, 3]);
        var db = new LibraryDatabase(settings.Workspace, settings.Songs);
        db.RegisterSource(external);
        db.Scan();
        var map = db.Search("Platter").Single();
        var plan = db.PrepareSetDeletion(map);
        Check(plan.Count == 2, "the full indexed set is included even when only one difficulty matches");
        DateTime stamp = File.GetLastWriteTimeUtc(first);
        string original = File.ReadAllText(first);
        File.WriteAllText(first, original.Replace("Rain", "Drop"));
        File.SetLastWriteTimeUtc(first, stamp);
        try { plan.Recycle(_ => throw new Exception("a changed file reached the recycler")); throw new Exception("stale deletion accepted"); }
        catch (IOException) { }
        File.WriteAllText(first, original);
        File.SetLastWriteTimeUtc(first, stamp);
        var otherPlan = db.PrepareSetDeletion(LibraryDatabase.ReadMetadata(other)!);
        WorkspaceProject.Create(settings.Workspace, BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(other)]), settings.Songs);
        try { otherPlan.Recycle(_ => throw new Exception("a linked file reached the recycler")); throw new Exception("project link ignored"); }
        catch (InvalidOperationException) { }

        var view = new EditorView(false);
        var canvas = new RecordingCanvas();
        int calls = 0;
        view.RecycleLibraryFiles = files =>
        {
            calls++;
            Check(files.Count == 2 && files.Contains(first) && files.Contains(second), "only the selected directory's indexed files are recycled");
            foreach (string path in files) File.Move(path, path + ".trashed");
        };
        try
        {
            view.InitializeLibrary(true, settings);
            Wait(() => view.LibrarySetTotal == 3);
            view.PointerDown(260, 102, 0, false, false); view.PointerUp(260, 102, 0);
            view.PasteLibraryText("Platter");
            Wait(() => view.LibrarySetTotal == 1);
            foreach (int cancel in new[] { 27, 13, 0 })
            {
                Prompt();
                if (cancel == 0) Click("mac.cancel"); else view.KeyDown(cancel, false, false);
                Check(!view.DiscardConfirmationVisible && calls == 0 && File.Exists(first) && File.Exists(second), "cancelling preserves all files");
            }
            var recycle = view.RecycleLibraryFiles;
            view.RecycleLibraryFiles = _ => throw new IOException(L.Get("library.recycleFailed"), new IOException("Shell error"));
            Prompt();
            Click("library.recycleSet");
            Wait(() => view.ErrorVisible);
            Check(!view.DiscardConfirmationVisible && File.Exists(first) && File.Exists(second), "a recycling failure never falls back to permanent deletion");
            view.KeyDown(27, false, false);
            Wait(() => !view.ErrorVisible && view.LibrarySetTotal == 1);
            view.RecycleLibraryFiles = recycle;
            Prompt();
            Click("library.recycleSet");
            Wait(() => view.LibrarySetTotal == 0 && !view.DiscardConfirmationVisible);
            Check(calls == 1 && !File.Exists(first) && !File.Exists(second), "one confirmation recycles the complete set once");
            Check(new[] { other, ignored, nested, audio }.All(File.Exists), "same-title copies, other modes, subfolders and shared resources survive");
            Check(db.Search("").Count == 2 && !view.IsDirty, "the index refreshes without editing content");
            view.KeyDown(70, true, false); view.KeyDown(65, true, false); view.PasteLibraryText("Cup");
            Wait(() => view.LibrarySetTotal == 1);
            Directory.Move(Path.GetDirectoryName(nested)!, Path.Combine(root, "Moved"));
            view.PointerDown(320, 222, 2, false, false); Paint();
            Click("library.deleteSet");
            Wait(() => view.ErrorVisible);
            view.KeyDown(27, false, false);
            Wait(() => view.LibrarySetTotal == 0);
            Check(calls == 1 && File.Exists(Path.Combine(root, "Moved", "Cup.osu")), "missing folders refresh without recycling another copy");
        }
        finally { view.StopFileMonitoring(); view.CompleteLibraryCacheWrites(); view.CloseLibrary(); }

        void Paint() { canvas.Clear(); view.Render(canvas, 980, 620); }
        void Wait(Func<bool> done)
        {
            for (int i = 0; i < 500; i++)
            {
                Paint();
                if ((!view.LibraryLoading || view.ErrorVisible) && done()) return;
                if (view.ErrorVisible) break;
                Thread.Sleep(10);
            }
            throw new Exception("Set deletion did not settle: " + string.Join(" | ", canvas.Texts.Select(t => t.Value)));
        }
        void Click(string key)
        {
            var label = canvas.Texts.Last(t => t.Value == L.Get(key));
            view.PointerDown(label.X + 2, label.Y + 2, 0, false, false); view.PointerUp(label.X + 2, label.Y + 2, 0);
            Paint();
        }
        void Prompt()
        {
            view.PointerDown(320, 222, 2, false, false); Paint();
            Check(!canvas.Texts.Any(t => t.Value == L.Get("library.deleteProject")), "a source card has no project deletion action");
            Click("library.deleteSet");
            Wait(() => canvas.Texts.Any(t => t.Value == L.Get("library.deleteSetHelp", 2)));
            Check(view.DiscardConfirmationVisible && canvas.Texts.Any(t => t.Value == L.Get("library.deleteSetPrompt")), "deletion requires explicit confirmation");
        }
    }

    private static string WriteMap(string folder, string difficulty, int mode = 2)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, difficulty + ".osu");
        File.WriteAllText(path, $"osu file format v14\n[General]\nMode:{mode}\n[Metadata]\nTitle:Same song\nArtist:Artist\nCreator:Mapper\nVersion:{difficulty}\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,192,1000,1,0,0:0:0:0:");
        return path;
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
