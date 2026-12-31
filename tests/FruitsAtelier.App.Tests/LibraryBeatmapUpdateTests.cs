using System.Collections.Concurrent;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FruitsAtelier.App.Editor;
using FruitsAtelier.Core;
using Microsoft.Data.Sqlite;
using L = FruitsAtelier.Localization.Strings;

internal static class LibraryBeatmapUpdateTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    public static void Run()
    {
        string parent = OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetFullPath("artifacts/tests");
        string root = Path.Combine(parent, "beatmap-updates-" + Guid.NewGuid().ToString("N"));
        var settings = new LibrarySettings { Workspace = Path.Combine(root, "Workspace"), Songs = Path.Combine(root, "osu", "Songs"), MapperUsernames = ["Mapper"] };
        string folder = Path.Combine(settings.Songs, "Example");
        Directory.CreateDirectory(folder);
        try
        {
            string[] names = ["Rain", "Platter", "Cup", "Salad"];
            string[] paths = names.Select(n => Path.Combine(folder, n + ".osu")).ToArray();
            var original = names.Select((name, i) => Map(100, i + 1, name, 100)).ToArray();
            for (int i = 0; i < paths.Length; i++) File.WriteAllBytes(paths[i], original[i]);
            var rows = paths.Select(p => LibraryDatabase.ReadMetadata(p)!).ToArray();
            using var seed = new HttpClient(new Website(original));
            var initial = new LibraryBeatmapUpdates(seed).CheckAsync(settings.Workspace, rows[..3], default).GetAwaiter().GetResult()!;
            Check(initial.Length == 3 && initial.All(v => v.State == BeatmapVersionState.Current), "byte-for-byte matches establish the baseline");

            var online = original.ToArray();
            online[0] = Map(100, 1, names[0], 222);
            online[1] = Map(100, 2, names[1], 223);
            online[3] = Map(100, 4, names[3], 224);
            string localOnly = Path.Combine(folder, "Unpublished.osu");
            File.WriteAllBytes(localOnly, Map(100, 0, "Unpublished", 100));
            var project = BeatmapProject.FromDocuments(paths.Append(localOnly).Select(p => OsuBeatmapReader.ReadFile(p)).ToArray());
            var session = WorkspaceProject.Create(settings.Workspace, project, settings.Songs);
            var before = Directory.GetFiles(session.Directory).ToDictionary(p => p, WorkspaceProject.Hash);
            Check(before.Keys.Any(p => p.EndsWith(".catchsync")), "fixture has real synchronization baselines");
            File.AppendAllText(paths[2], "\r\n");
            string local = WorkspaceProject.Hash(paths[2]);
            var site = new Website(online);
            using var http = new HttpClient(site);
            var clock = new Clock();
            var diagnostics = new ConcurrentQueue<string>();
            var client = new LibraryBeatmapUpdates(http, clock, diagnostics.Enqueue);
            var versions = client.CheckAsync(settings.Workspace, rows, default).GetAwaiter().GetResult()!;
            Check(versions.Select(v => v.State).SequenceEqual(new[] { BeatmapVersionState.Available, BeatmapVersionState.Available,
                BeatmapVersionState.Local, BeatmapVersionState.Different }), "local edits and unknown direction stay distinct");
            Reject([versions[2]]);
            File.AppendAllText(paths[0], "\n");
            Reject([versions[0]]);
            Check(File.ReadAllBytes(paths[0]).Length > original[0].Length && site.Requests.Count == 1, "a stale selection cannot start a download");
            File.WriteAllBytes(paths[0], original[0]);

            File.WriteAllText(Path.Combine(settings.Workspace, "library-view.json"),
                JsonSerializer.Serialize(new { FavouriteKeys = new[] { session.Directory } }));
            var view = new EditorView(false);
            var canvas = new RecordingCanvas();
            try
            {
                view.InitializeLibrary(true, settings);
                Wait(() => view.LibrarySetTotal == 1 && !view.LibraryLoading);
                view.SaveLibraryMemory(); view.CompleteLibraryCacheWrites(); view.StopFileMonitoring();

                site.Requests.Clear();
                client.Refresh();
                view = new EditorView(false) { BeatmapUpdates = client };
                view.InitializeLibrary(true, settings);
                var startupField = typeof(EditorView).GetField("libraryStartupTask", PrivateInstance)!;
                var startup = startupField.GetValue(view);
                startupField.SetValue(view, new TaskCompletionSource<(LibraryDatabase, string, string)>().Task);
                Wait(() => Has("library.beatmap.review", 3) && Has("library.beatmap.local"));
                Check(view.LibraryLoading && site.Requests.Count == 1, "All songs checks linked preview files before the catalog is ready");
                Check(!Has("library.beatmap.unchecked"), "an unpublished sibling has no version label");
                var buttons = new[] { L.Get("library.continue"), L.Get("library.beatmap.check"), L.Get("library.beatmap.review", 3) }
                    .Select(label => canvas.Texts.Single(t => t.Value == label))
                    .Select(text => canvas.Outlines.Last(o => o.Bounds.Contains(text.X, text.Y))).ToArray();
                Check(buttons.All(b => b.Bounds.Height == buttons[0].Bounds.Height && b.Color == buttons[0].Color),
                    "Library editing and update actions have matching borders and heights");
                var firstQuery = typeof(EditorView).GetField("searchTask", PrivateInstance)!;
                firstQuery.SetValue(view, new TaskCompletionSource<LibraryBrowser>().Task);
                startupField.SetValue(view, startup);
                Wait(() => typeof(EditorView).GetField("libraryScanProgress", PrivateInstance)!.GetValue(view) is LibraryScanProgress { Files: >= 5 }
                    && typeof(EditorView).GetField("scanTask", PrivateInstance)!.GetValue(view) is null);
                Check(Has("library.beatmap.review", 3), "startup indexing finishes while the initial query is pending");
                firstQuery.SetValue(view, null);
                Wait(() =>
                {
                    Check(Has("library.beatmap.review", 3), "unpublished difficulties do not reset a completed preview check");
                    return !view.LibraryLoading;
                });
                Check(Has("library.beatmap.review", 3) && site.Requests.Count == 1, "the live listing retains the startup result");
                Click(L.Get("library.favourites"));
                Wait(() => !view.LibraryLoading && view.LibrarySetTotal == 1);
                Check(Has("library.beatmap.review", 3) && Has("library.beatmap.local"), "Favourites shares the All songs comparison");
                site.Requests.Clear();
                view.KeyDown(116, false, false);
                Wait(() => !view.LibraryLoading && Has("library.beatmap.review", 3));
                Click(L.Get("library.all"));
                Check(Has("library.beatmap.review", 3) && Has("library.beatmap.local") && site.Requests.Count == 1,
                    "All songs immediately shows a linked project's Favourites result after F5");
                Click(L.Get("library.myMaps"));
                // The previous tab's read-only cards can show the same update counts during the switch.
                Wait(() => !view.LibraryLoading && view.LibrarySetTotal == 1 && Has("library.beatmap.review", 3) && Has("library.beatmap.availableCount", 2));
                Check(Has("library.beatmap.availableCount", 2) && Has("library.beatmap.differentCount", 1) && Has("library.beatmap.local"),
                    "project rows use the linked .osu and distinguish version states");
                ToggleChecks();
                Check(!view.LibrarySettings.CheckBeatmapUpdates && Has("library.continue") && Has("library.visitWeb")
                    && !Has("library.beatmap.check") && !Has("library.beatmap.review", 3) && !Has("library.beatmap.availableCount", 2)
                    && !Has("library.beatmap.differentCount", 1) && !Has("library.beatmap.local") && !Has("library.beatmap.unchecked"),
                    "disabled checks hide cached comparisons and controls, retaining editing and the manual web link");
                ToggleChecks();
                Check(Has("library.beatmap.review", 3) && site.Requests.Count == 1, "re-enabling checks reuses a fresh comparison");
                Click(L.Get("library.beatmap.review", 3));
                Check(Has("library.beatmap.confirm", 2) && site.Requests.Count == 1, "only verified updates are preselected, no downloads on review");
                view.KeyDown(13, false, false); Paint();
                Check(!view.DiscardConfirmationVisible, "Enter cancels");
                Click(L.Get("library.beatmap.review", 3));
                view.KeyDown(27, false, false); Paint();
                Check(!view.DiscardConfirmationVisible && site.Requests.Count == 1, "Escape cancels");
                Click(L.Get("library.beatmap.review", 3));
                Click("Platter");
                Click("Rain");
                Click(L.Get("library.beatmap.confirm", 0));
                Check(view.DiscardConfirmationVisible && site.Requests.Count == 1, "zero selection cannot commit");
                Click("Rain");
                Click(L.Get("library.beatmap.confirm", 1));
                Wait(() => !view.DiscardConfirmationVisible && !view.LibraryLoading && Has("library.beatmap.availableCount", 1));
                Check(site.Requests.Select(r => r.Path).SequenceEqual(new[] { "/beatmapsets/100", "/osu/1" }), "one public page and one checked file only");
                Check(File.ReadAllBytes(paths[0]).SequenceEqual(online[0]) && File.ReadAllBytes(paths[1]).SequenceEqual(original[1])
                    && WorkspaceProject.Hash(paths[2]) == local && File.ReadAllBytes(paths[3]).SequenceEqual(original[3]), "only checked bytes changed");
                Check(view.LibraryVisible && !view.SynchronizationVisible && before.All(kv => WorkspaceProject.Hash(kv.Key) == kv.Value),
                    "Library leaves project, manifest and synchronization baselines untouched");
                string backups = Path.Combine(settings.Workspace, ".sync-history", "beatmap-updates");
                Check(Directory.GetFiles(backups, "*.osu", SearchOption.AllDirectories).Any(p => File.ReadAllBytes(p).SequenceEqual(original[0])), "recoverable original");
                online[1] = original[1];
                view.KeyDown(116, false, false); Paint();
                Check(!Has("library.beatmap.availableCount", 1) && !Has("library.beatmap.review", 2), "F5 drops displayed results immediately");
                Wait(() => Has("library.beatmap.review", 1) && Has("library.beatmap.local") && !view.LibraryLoading);
                Check(site.Requests.Count == 3 && site.Requests.Last().Path == "/beatmapsets/100", "F5 renews the page, retaining local match history");
                Check(Has("library.beatmap.current") && Has("library.beatmap.check"), "matched difficulties and a set-specific refresh are visible");
                online[3] = original[3];
                Click(L.Get("library.beatmap.check"));
                Wait(() => Has("library.beatmap.checking"));
                Check(canvas.Circles.Any(c => c.X > 314 && c.X < 630 && c.Radius == 1.25f), "checking card animates");
                Check(Has("library.beatmap.review", 1), "refreshing keeps the difficulty list in place");
                Click(L.Get("library.beatmap.review", 1));
                Check(!view.DiscardConfirmationVisible, "a pending refresh cannot apply an old comparison");
                Wait(() => Has("library.beatmap.check") && Has("library.beatmap.current") && !Has("library.beatmap.review", 1));
                Check(site.Requests.Count == 4 && site.Requests.Last().Path == "/beatmapsets/100"
                    && WorkspaceProject.Hash(paths[2]) == local, "manual refresh bypasses just this page and performs no downloads");
                site.NextResponse = new(HttpStatusCode.TooManyRequests) { Headers = { RetryAfter = new(TimeSpan.FromSeconds(45)) } };
                Click(L.Get("library.beatmap.check"));
                Wait(() => client.Pause is { Status: 429, Seconds: 45 } && Has("library.beatmap.current") && Has("library.beatmap.check"));
                Check(L.Get("library.beatmap.paused", 429, 45).Split('\n').All(line => canvas.Texts.Any(t => t.Value == line))
                    && !Has("library.beatmap.unavailable"), "site backoff shows the status and countdown without replacing valid results");
                ToggleChecks();
                Check(!Has("library.beatmap.current") && L.Get("library.beatmap.paused", 429, 45).Split('\n')
                    .All(line => !canvas.Texts.Any(t => t.Value == line)), "disabled checks hide matches and the site countdown");
                ToggleChecks();
                view.KeyDown(116, false, false);
                Wait(() => !view.LibraryLoading && Has("library.beatmap.unchecked"));
                clock.Advance(44);
                Thread.Sleep(300); Paint();
                Check(client.Pause is { Seconds: 1 } && site.Requests.Count == 5 && !Has("library.beatmap.unavailable")
                    && !canvas.Circles.Any(c => c.Radius == 1.25f), "F5 respects Retry-After without marking queued cards unavailable");
                Check(diagnostics.Single().Contains("beatmapsets/100 HTTP 429, Retry-After=45, pause=45s"),
                    "the log identifies the triggering response once, including the server delay");
                clock.Advance(1);
                Wait(() => Has("library.beatmap.current") && Has("library.beatmap.local"));
                Check(site.Requests.Count == 6 && client.Pause is null, "visible checks resume automatically after the pause");
                ToggleChecks();
                view.KeyDown(116, false, false);
                Wait(() => !view.LibraryLoading);
                Click(L.Get("library.all"));
                Wait(() => !view.LibraryLoading);
                Thread.Sleep(1100); Paint();
                Check(site.Requests.Count == 6 && !Has("library.beatmap.checking") && !Has("library.beatmap.unchecked")
                    && !canvas.Circles.Any(c => c.Radius == 1.25f), "disabled checks stay off across F5 and tab changes");
                site.Requests.Clear();
                site.BlockFirstRequest = true;
                ToggleChecks();
                Wait(() => site.Requests.Count == 1 && Has("library.beatmap.checking"));
                var pending = (Task)typeof(EditorView).GetField("versionTask", PrivateInstance)!.GetValue(view)!;
                ToggleChecks();
                Wait(() => pending.IsCompleted);
                Check(pending.IsCanceled && site.Requests.Count == 1 && !Has("library.beatmap.checking"),
                    "disabling checks cancels an outstanding response");
                ToggleChecks();
                Wait(() => site.Requests.Count == 2 && Has("library.beatmap.current"));
                view.RequestLibraryOpen = (map, select) => view.BeginLibraryOpen(map, selectDifficulty: select);
                var title = canvas.Texts.First(t => t.Value == "Set 100" && t.X == 314);
                view.PointerDoubleClick(title.X + 2, title.Y + 2, false, false);
                Wait(() => view.WorkspaceSession?.Manifest.Difficulties[2].SourceHash == local);
                Check(view.DifficultySyncState(2) == WorkspaceSyncState.Current,
                    "an automatically accepted sibling cannot reopen an empty whole-map prompt before the rescan");
                Wait(() => view.SynchronizationVisible && !view.SynchronizationBusy && !view.LibraryVisible);
                Check(view.WorkspaceSession?.Directory == session.Directory && Has("sync.allExternal"),
                    "normal project open reaches existing resolve");
            }
            finally { view.StopFileMonitoring(); view.CompleteLibraryCacheWrites(); }

            site.BadDownload = true;
            Reject([versions[1]]);
            Check(File.ReadAllBytes(paths[1]).SequenceEqual(original[1]) && Directory.GetFiles(folder, "*.tmp").Length == 0, "wrong download hash leaves no changes");
            foreach (var (status, wait) in new[] { (HttpStatusCode.Forbidden, 120), (HttpStatusCode.ServiceUnavailable, 30) })
            {
                site.NextResponse = new(status);
                if (status == HttpStatusCode.ServiceUnavailable) site.NextResponse.Headers.RetryAfter = new(clock.GetUtcNow().AddSeconds(4));
                int sent = site.Requests.Count;
                Check(client.CheckAsync(settings.Workspace, rows, default, refresh: true).GetAwaiter().GetResult() is null
                    && client.Pause == ((int)status, wait), "the fallback and minimum wait apply to the correct site response");
                Check(client.CheckAsync(settings.Workspace, rows, default).GetAwaiter().GetResult() is null
                    && site.Requests.Count == sent + 1, "no HTTP calls are issued during a site pause");
                if (status == HttpStatusCode.ServiceUnavailable)
                    Check(diagnostics.Last().EndsWith("requestsLast60s=1"), "requests before a two-minute pause expire from the diagnostic count");
                clock.Advance(wait);
            }
            site.NextResponse = new(HttpStatusCode.NotFound);
            Check(client.CheckAsync(settings.Workspace, rows, default, refresh: true).GetAwaiter().GetResult()!
                .All(f => f.State == BeatmapVersionState.Unavailable) && client.Pause is null && diagnostics.Last().Contains("HTTP 404"),
                "a missing page affects only its own set");
            site.NextResponse = new(HttpStatusCode.OK) { Content = new StringContent("<html></html>") };
            Check(client.CheckAsync(settings.Workspace, rows, default, refresh: true).GetAwaiter().GetResult()!
                .All(f => f.State == BeatmapVersionState.Unavailable) && client.Pause is null && diagnostics.Last().Contains("InvalidDataException"),
                "malformed page data is distinguishable from a site pause");
            string copy = Path.Combine(root, "Other Rain.osu");
            File.WriteAllBytes(copy, Map(100, 1, "Rain", 235));
            var copies = client.CheckAsync(settings.Workspace, [rows[0], LibraryDatabase.ReadMetadata(copy)!], default, refresh: true).GetAwaiter().GetResult()!;
            Check(copies[0].State == BeatmapVersionState.Current && copies[1].State == BeatmapVersionState.Different,
                "two local paths sharing an online ID compare independently");
            LinkedDifficulty(root);
            VisibleOnly(settings);
            Console.WriteLine("PASS visible beatmap checks, confirmation, selected downloads, backups and deferred synchronization");

            void Reject(LibraryBeatmapVersion[] selection)
            {
                try { client.ApplyAsync(settings.Workspace, selection, default).GetAwaiter().GetResult(); }
                catch (Exception e) when (e is InvalidDataException or IOException) { return; }
                throw new Exception("Unexpected beatmap update.");
            }
            bool Has(string key, params object[] args) => canvas.Texts.Any(t => t.Value == L.Get(key, args));
            void ToggleChecks()
            {
                view.OpenSettings(); Paint();
                var bounds = view.SettingsBounds;
                view.Wheel(bounds.Right - 60, bounds.Y + 200, -12000, false); Paint();
                Click(L.Get("settings.checkBeatmapUpdates"));
                view.ApplySettings(Path.Combine(root, "settings.json"));
                view.KeyDown(27, false, false); Paint();
            }
            void Paint() { canvas.Clear(); view.Render(canvas, 980, 660); }
            void Wait(Func<bool> done)
            {
                for (int i = 0; i < 3000; i++)
                {
                    Paint();
                    if (done()) return;
                    if (view.ErrorVisible && !view.SynchronizationBusy) break;
                    Thread.Sleep(10);
                }
                throw new Exception($"Update did not settle ({view.CurrentDifficultyName}, {view.DifficultySyncState(0)}): " + string.Join(" | ", canvas.Texts.Select(t => t.Value)));
            }
            void Click(string label)
            {
                var text = canvas.Texts.Last(t => t.Value == label);
                view.PointerDown(text.X + 2, text.Y + 2, 0, false, false);
                view.PointerUp(text.X + 2, text.Y + 2, 0);
                Paint();
            }
        }
        finally
        {
            for (int attempt = 0; ; attempt++)
                try { Directory.Delete(root, true); break; }
                catch (IOException) when (attempt < 20) { Thread.Sleep(50); }
        }
    }

    private static void LinkedDifficulty(string root)
    {
        var settings = new LibrarySettings { Workspace = Path.Combine(root, "Linked"), Songs = Path.Combine(root, "Second", "Songs") };
        string folder = Path.Combine(settings.Songs, "Linked"), other = Path.Combine(settings.Songs, "First");
        Directory.CreateDirectory(folder); Directory.CreateDirectory(other);
        File.WriteAllBytes(Path.Combine(other, "Other.osu"), Map(10, 0, "Other", 100));
        string target = Path.Combine(folder, "Overdose.osu"), sibling = Path.Combine(folder, "Rain.osu");
        byte[] online = Map(20, 1, "Overdose", 100), rain = Map(20, 2, "Rain", 100);
        File.WriteAllBytes(target, online); File.WriteAllBytes(sibling, rain);
        var project = BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(target), OsuBeatmapReader.ReadFile(sibling)]);
        var session = WorkspaceProject.Create(settings.Workspace, project, settings.Songs);
        var site = new Website([online, rain]);
        using var http = new HttpClient(site);
        var client = new LibraryBeatmapUpdates(http);
        var view = new EditorView(false) { BeatmapUpdates = client };
        var canvas = new RecordingCanvas();
        void Paint() { canvas.Clear(); view.Render(canvas, 980, 660); }
        bool Detail(string name) => canvas.Texts.Any(t => t.X >= 660 && t.Value == name);
        void Wait(Func<bool> ready)
        {
            for (int i = 0; i < 1500; i++)
            {
                Paint();
                if (ready()) return;
                Thread.Sleep(10);
            }
            throw new Exception("Linked difficulty timed out: " + string.Join(" | ", canvas.Texts.Select(t => t.Value)));
        }
        void Click(string label, int button = 0)
        {
            var t = canvas.Texts.Last(t => t.Value == label);
            view.PointerDown(t.X + 2, t.Y + 2, button, false, false);
            view.PointerUp(t.X + 2, t.Y + 2, button); Paint();
        }
        try
        {
            view.InitializeLibrary(true, settings);
            view.RequestLibraryOpen = (map, select) => view.BeginLibraryOpen(map, selectDifficulty: select);
            Wait(() => view.LibrarySetTotal == 2 && !view.LibraryLoading);
            Click("Set 20");
            Wait(() => Detail("Overdose") && Detail(L.Get("library.beatmap.current")));
            Click("Overdose");
            Wait(() => !view.LibraryVisible && !view.LibraryOpening && !view.SynchronizationBusy && !view.LibraryLoading);
            Check(view.CurrentDifficultyName == "Overdose", "The chosen linked difficulty opens.");
            view.ShowLibrary();
            Wait(() => view.LibraryVisible && !view.LibraryLoading);
            Check(Detail("Set 20") && Detail("Overdose") && Detail("Rain") && !Detail("Other"),
                "All songs must restore the linked set and its difficulty list after editing.");
            Click("Set 10");
            Wait(() => Detail("Other"));
            view.LoadWorkspace(WorkspaceProject.Open(session.Directory));
            Wait(() => !view.LibraryOpening && !view.SynchronizationBusy);
            view.ShowLibrary();
            Wait(() => view.LibraryVisible);
            Check(Detail("Overdose") && !Detail("Other"), "Returning selects the open project even when a different card was cached.");

            File.AppendAllText(target, "\r\n");
            byte[] local = File.ReadAllBytes(target);
            Wait(() => Detail(L.Get("library.beatmap.local")) && !view.LibraryLoading);
            var name = canvas.Texts.Single(t => t.Value == "Overdose");
            var status = canvas.Texts.Single(t => t.X >= 660 && t.Value == L.Get("library.beatmap.local"));
            view.PointerMove(name.X, name.Y + 3, false, false); Paint();
            var row = canvas.Fills.Single(f => f.Bounds.Width == 296 && f.Bounds.Contains(name.X, name.Y + 3)).Bounds;
            Check(Math.Abs(name.Y - row.Y - (row.Bottom - status.Y - status.Size - 4)) < 1,
                "The difficulty and status must have equal outer margins.");
            Click("Rain", 2);
            Check(!canvas.Texts.Any(t => t.Value == L.Get("library.beatmap.force")), "A current row cannot be force updated.");
            Click("Overdose", 2); Click(L.Get("library.beatmap.force"));
            Check(view.DiscardConfirmationVisible && canvas.Texts.Any(t => t.Value == L.Get("library.beatmap.confirm", 1)),
                "Only the clicked local difficulty is selected.");
            view.KeyDown(27, false, false); Paint();
            Check(!site.Requests.Any(r => r.Path.StartsWith("/osu/")) && File.ReadAllBytes(target).SequenceEqual(local),
                "Cancelling a forced update must not download or write.");
            Click(L.Get("library.beatmap.local"), 2); Click(L.Get("library.beatmap.force"));
            Click(L.Get("library.beatmap.confirm", 1));
            Wait(() => !view.DiscardConfirmationVisible && !view.LibraryLoading && !Detail(L.Get("library.beatmap.local"))
                && canvas.Texts.Count(t => t.X >= 660 && t.Value == L.Get("library.beatmap.current")) == 2);
            Check(site.Requests.Where(r => r.Path.StartsWith("/osu/")).Select(r => r.Path).SequenceEqual(["/osu/1"])
                && File.ReadAllBytes(target).SequenceEqual(online) && File.ReadAllBytes(sibling).SequenceEqual(rain)
                && Directory.GetFiles(Path.Combine(settings.Workspace, ".sync-history", "beatmap-updates"), "*.osu", SearchOption.AllDirectories)
                    .Any(file => File.ReadAllBytes(file).SequenceEqual(local)), "Force update backs up and replaces only the selected .osu.");
        }
        finally { view.StopFileMonitoring(); view.CompleteLibraryCacheWrites(); }
    }

    private static void VisibleOnly(LibrarySettings settings)
    {
        settings.Workspace += "-visible";
        for (int i = 101; i <= 120; i++)
        {
            string folder = Path.Combine(settings.Songs, i.ToString());
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "Rain.osu");
            File.WriteAllBytes(path, Map(i, i == 101 ? 0 : i == 102 ? -1 : 1, "Rain", 100));
            if (i == 101)
            {
                var session = WorkspaceProject.Create(settings.Workspace, BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(path)]), settings.Songs);
                session.Project.Difficulties.Add(new() { Name = "HS", FaOnly = true, Document = new MapDocument() });
                WorkspaceProject.Save(session, session.Project);
            }
            if (i == 116) File.WriteAllBytes(Path.Combine(folder, "A.osu"), Map(i, 0, "Unpublished", 100));
        }
        var site = new Website([Map(100, 1, "Rain", 100)]);
        using var http = new HttpClient(site);
        var view = new EditorView(false);
        var canvas = new RecordingCanvas();
        try
        {
            view.InitializeLibrary(true, settings);
            var start = DateTime.UtcNow;
            while ((view.LibrarySetTotal != 21 || view.LibraryLoading) && DateTime.UtcNow - start < TimeSpan.FromSeconds(45))
            { Paint(); Thread.Sleep(10); }
            Check(view.LibrarySetTotal == 21 && !view.LibraryLoading, "prefetched page contains offscreen sets");
            view.StopFileMonitoring();
            // The first partial scan can anchor the viewport on any folder in enumeration order.
            view.Wheel(320, 250, 120 * view.LibrarySetTotal, false);
            Paint();
            var local = canvas.Texts.Single(t => t.X == 314 && t.Value == "Set 101");
            view.PointerDown(local.X + 2, local.Y + 2, 0, false, false);
            view.PointerUp(local.X + 2, local.Y + 2, 0);
            start = DateTime.UtcNow;
            do { Paint(); Thread.Sleep(10); } while (view.LibraryLoading && DateTime.UtcNow - start < TimeSpan.FromSeconds(5));
            string added = Path.Combine(settings.Songs, "121");
            Directory.CreateDirectory(added);
            File.WriteAllBytes(Path.Combine(added, "Rain.osu"), Map(121, 1, "Rain", 100));
            site.BlockFirstRequest = true;
            var browser = (LibraryBrowser)typeof(EditorView).GetField("libraryBrowser", PrivateInstance)!.GetValue(view)!;
            using (var writer = new SqliteConnection($"Data Source={Path.Combine(settings.Workspace, "library.db")};Pooling=False"))
            {
                writer.Open();
                using var transaction = writer.BeginTransaction();
                view.RefreshLibrary();
                lock (typeof(LibraryBrowser).GetField("gate", PrivateInstance)!.GetValue(browser)!)
                {
                    view.BeatmapUpdates = new(http);
                    start = DateTime.UtcNow;
                    while (site.Requests.IsEmpty && DateTime.UtcNow - start < TimeSpan.FromSeconds(5)) { Paint(); Thread.Sleep(10); }
                    Check(!site.Requests.IsEmpty && view.LibraryLoading, "visible checks start with the scan writer and paging gate blocked");
                }
                transaction.Rollback();
            }
            start = DateTime.UtcNow;
            do { Paint(); Thread.Sleep(10); } while ((view.LibraryLoading || view.LibrarySetTotal != 22) && DateTime.UtcNow - start < TimeSpan.FromSeconds(8));
            Check(view.LibrarySetTotal == 22 && !view.LibraryLoading && site.Requests.Count == 1,
                "the local scan publishes a new set while the first website response is stalled");
            Check(site.Requests.TryPeek(out var stalled) && stalled.Path == "/beatmapsets/100", "local selection does not request a website page");
            Check(canvas.Texts.Any(t => t.X > 660 && t.Value == "HS")
                && !canvas.Texts.Any(t => (t.X > 660 || t.X > 314 && (t.Y == local.Y + 43 || t.Y == local.Y + 129))
                    && (t.Value == L.Get("library.beatmap.unchecked") || t.Value == L.Get("library.beatmap.checking"))),
                "FA-only and invalid-ID cards and difficulties have no pending labels");
            var queued = canvas.Texts.Single(t => t.X == 314 && t.Value == "Set 103");
            bool QueuedSpinner() => canvas.Circles.Count(c => c.Radius == 1.25f && Math.Abs(c.Y - (queued.Y + 50)) < 6) == 8;
            Check(QueuedSpinner(), "an unchecked card has a spinner while another request is outstanding");
            view.PointerDown(queued.X + 2, queued.Y + 2, 0, false, false); Paint();
            Check(QueuedSpinner(), "pressing the card keeps its queued spinner visible");
            view.PointerUp(queued.X + 2, queued.Y + 2, 0); Paint();
            Check(QueuedSpinner() && site.Requests.Count == 1, "selecting a card keeps its spinner without starting another request");
            view.Wheel(320, 250, -240, false); Paint();
            view.Wheel(320, 250, -240, false); Paint();
            var visible = canvas.Texts.Where(t => t.X == 314 && t.Y < 578 && t.Value.StartsWith("Set "))
                .Select(t => "/beatmapsets/" + t.Value[4..]).ToArray();
            Check(canvas.Texts.Any(t => t.Value == L.Get("library.beatmap.unchecked"))
                && canvas.Circles.Count(c => c.Radius == 1.25f) >= 8 * visible.Length, "queued visible cards animate before the first response");
            start = DateTime.UtcNow;
            while (site.Requests.Count < 2 && DateTime.UtcNow - start < TimeSpan.FromSeconds(2)) { Paint(); Thread.Sleep(10); }
            Check(site.Requests.Count >= 2 && site.Requests.ElementAt(1).Path == visible[0],
                "scrolling cancels an in-flight offscreen page before its timeout");
            while (site.Requests.Count < visible.Length + 3 && DateTime.UtcNow - start < TimeSpan.FromSeconds(12)) { Paint(); Thread.Sleep(10); }
            var calls = site.Requests.Skip(1).ToArray();
            Check(calls.Select(c => c.Path).SequenceEqual(visible.Concat(["/beatmapsets/117", "/beatmapsets/118"])),
                "visible cards precede the two adjacent preloaded rows, including a mixed set with an unpublished first difficulty");
            Check(site.Requests.Zip(calls).All(pair => pair.Second.Time - pair.First.Time >= TimeSpan.FromMilliseconds(980)),
                "page checks keep their rate limit across scroll cancellation");
            Check(calls[^1].Time - calls[^2].Time >= TimeSpan.FromMilliseconds(2950), "adjacent preloads remain spaced by three seconds");
            Paint();
            Check(canvas.Texts.Count(t => t.X > 314 && t.X < 636 && t.Value == L.Get("library.beatmap.current")) == visible.Length
                && !canvas.Circles.Any(c => c.Radius == 1.25f), "matching cards replace the spinner with a positive result");
            view.RefreshLibrary();
            start = DateTime.UtcNow;
            do
            {
                Paint();
                Check(canvas.Texts.Count(t => t.X > 314 && t.X < 636 && t.Value == L.Get("library.beatmap.current")) == visible.Length,
                    "a local index refresh retains all visible version labels");
                Thread.Sleep(10);
            } while (view.LibraryLoading && DateTime.UtcNow - start < TimeSpan.FromSeconds(45));
            Check(!view.LibraryLoading && site.Requests.Count == calls.Length + 1, "unchanged pages do not requery the website");
            view.Wheel(320, 250, 480, false); Paint();
            Check(QueuedSpinner(), "scrolling back shows the pending card");
            view.PointerDown(40, 196, 0, false, false); view.PointerUp(40, 196, 0); Paint();
            Check(QueuedSpinner(), "the pending card keeps its spinner while the next tab loads");
            view.KeyDown(27, false, false); Paint();
            Thread.Sleep(1150); Paint();
            Check(site.Requests.Count == calls.Length + 1, "a hidden list has no queued requests");
        }
        finally { view.StopFileMonitoring(); view.CompleteLibraryCacheWrites(); }

        void Paint() { canvas.Clear(); view.Render(canvas, 980, 620); }
    }

    private static byte[] Map(int set, int id, string name, int x) => Encoding.UTF8.GetBytes(
        $"osu file format v14\r\n[General]\r\nMode:2\r\n[Metadata]\r\nTitle:Set {set}\r\nArtist:Artist\r\nCreator:Mapper\r\nVersion:{name}\r\nBeatmapID:{id}\r\nBeatmapSetID:{set}\r\n[TimingPoints]\r\n0,500,4,1,0,100,1,0\r\n[HitObjects]\r\n{x},192,1000,1,0,0:0:0:0:\r\n");

    private sealed class Clock : TimeProvider
    {
        private long seconds;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddSeconds(Interlocked.Read(ref seconds));
        public override long GetTimestamp() => base.GetTimestamp() + Interlocked.Read(ref seconds) * TimestampFrequency;
        public void Advance(int amount) => Interlocked.Add(ref seconds, amount);
    }

    private sealed class Website(byte[][] files) : HttpMessageHandler
    {
        public readonly ConcurrentQueue<(string Path, DateTime Time)> Requests = new();
        public bool BadDownload, BlockFirstRequest;
        public HttpResponseMessage? NextResponse;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var uri = request.RequestUri!;
            string path = uri.AbsolutePath;
            Check(request.Method == HttpMethod.Get && uri.Host == "osu.ppy.sh" && uri.Query == "" && request.Headers.Authorization is null
                && (path.StartsWith("/beatmapsets/") || path.StartsWith("/osu/")), "anonymous public website GET");
            Requests.Enqueue((path, DateTime.UtcNow));
            if (Interlocked.Exchange(ref NextResponse, null) is { } response) return Task.FromResult(response);
            if (BlockFirstRequest && Requests.Count == 1)
                return new TaskCompletionSource<HttpResponseMessage>().Task.WaitAsync(token);
            int id = int.Parse(uri.Segments.Last());
            byte[][] online = files.Length == 1 ? [Map(id, 1, "Rain", 100)] : files;
            var page = JsonSerializer.Serialize(new { id, beatmaps = online.Select((file, i) => new
                { id = i + 1, checksum = Convert.ToHexString(MD5.HashData(file)).ToLowerInvariant(), convert = false }) });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = path.StartsWith("/osu/")
                ? new ByteArrayContent(BadDownload ? [1, 2, 3] : files[id - 1])
                : new StringContent($"<script id=\"json-beatmapset\" type=\"application/json\">{page}</script>") });
        }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
