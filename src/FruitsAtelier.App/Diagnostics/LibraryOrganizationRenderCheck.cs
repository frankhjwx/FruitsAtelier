using System.Reflection;
using System.Text.Json;
using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class LibraryOrganizationRenderCheck
{
    internal static void Run(D2DCanvas canvas)
    {
        string folder = Path.GetFullPath("artifacts/tests/library-organization-native");
        string root = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        var settings = new LibrarySettings { MapperUsernames = ["Alice"], Workspace = Path.Combine(root, "Workspace"), Songs = Path.Combine(root, "osu", "Songs") };
        var names = new[] { "A New Beginning", "After the Rain", "Blue Hour", "Beyond the Clouds", "Crystal Garden", "Daylight" };
        var paths = new List<string>();
        for (int i = 0; i < names.Length; i++)
        {
            string directory = Path.Combine(settings.Songs, names[i]); Directory.CreateDirectory(directory); paths.Add(directory);
            File.WriteAllText(Path.Combine(directory, "map.osu"), $"osu file format v14\n[General]\nMode:2\n[Metadata]\nTitle:{names[i]}\nArtist:Garden Ensemble\nBeatmapID:{(i == 0 ? 123 : 0)}\nBeatmapSetID:456\nCreator:{(i < 2 ? "Alice" : i < 4 ? "Bob" : "Citrus")}\nVersion:Rain\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,192,1000,1,0,0:0:0:0:");
        }
        WriteOsuCollectionFixture(settings.OsuRoot, paths[0]);
        Directory.CreateDirectory(settings.Workspace);
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (int dpi in new[] { 96, 144, 192 })
            foreach (var size in new[] { (1440, 900), (980, 620) })
            {
                L.SetLanguage(locale);
                File.WriteAllText(Path.Combine(settings.Workspace, "library-view.json"), JsonSerializer.Serialize(new
                {
                    Songs = new { Group = LibraryGrouping.Creator },
                    Collections = new[]
                    {
                        new { Id = "practice", Name = "CWC practice", Keys = paths.Take(3).ToArray() },
                        new { Id = "reference", Name = "Mapping references", Keys = paths.Skip(3).ToArray() },
                        new { Id = "edit", Name = "To edit", Keys = paths.Take(1).ToArray() }
                    },
                    Visits = new Dictionary<string, long> { [paths[0]] = DateTime.UtcNow.Ticks, [paths[1]] = DateTime.UtcNow.AddDays(-1).Ticks }
                }));
                var view = new EditorView(false);
                try
                {
                    canvas.Resize(size.Item1 * dpi / 96, size.Item2 * dpi / 96, dpi);
                    view.InitializeLibrary(true, settings); Capture("loading"); Wait(6); Capture("groups"); CaptureProgress();
                    Invoke("ToggleLibraryGroup", "A"); Wait(6); Capture("expanded");
                    for (int attempt = 0; attempt < 200; attempt++)
                    {
                        Paint();
                        var save = (Task?)typeof(EditorView).GetField("libraryPreviewSave", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view);
                        long revision = (long)typeof(EditorView).GetField("savedPreviewRevision", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                        var browser = (LibraryBrowser?)typeof(EditorView).GetField("libraryBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view);
                        var savedBrowser = typeof(EditorView).GetField("savedPreviewBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view);
                        if (save is { IsCompleted: true } && ReferenceEquals(savedBrowser, browser) && revision == browser?.ContentRevision) break;
                        Thread.Sleep(10);
                    }
                    view.SaveLibraryMemory(); view.StopFileMonitoring(); view.CloseLibrary();
                    view = new EditorView(false); view.InitializeLibrary(true, settings);
                    if (view.LibraryCachedRows == 0 || view.LibrarySetTotal != 6)
                        throw new InvalidOperationException("Warm Library startup did not restore cached rows before its first frame.");
                    Capture("warm-restart-first-frame"); Wait(6);

                    ClickOrder("libraryGroupBounds"); ClickOrder("librarySortBounds");
                    var entries = (System.Collections.ICollection)typeof(EditorView).GetField("contextItems", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                    if (entries.Count != Enum.GetValues<LibraryOrder>().Length) throw new InvalidOperationException("Library order menu did not switch on the first click.");
                    Capture("sort");
                    ClickOrder("libraryDirectionBounds"); Wait(6); Capture("direction-down");
                    if (!(bool)typeof(EditorView).GetField("libraryDescending", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)! || entries.Count != 0)
                        throw new InvalidOperationException("Library direction did not respond while Sort was open.");
                    ClickOrder("libraryGroupBounds"); ClickOrder("libraryDirectionBounds"); Wait(6); Capture("direction-up");
                    var database = new LibraryDatabase(settings.Workspace, settings.Songs);
                    var map = database.Search("A New Beginning").First();
                    Invoke("ShowCollectionDialog", map); Paint(); Capture("collections"); view.KeyDown(27, false, false); Paint();
                    var imported = OsuCollectionCatalog.Read(settings.OsuRoot).Collections.Single();
                    Invoke("SwitchLibraryCategory", false, false, false, imported.Id); Wait(1);
                    typeof(EditorView).GetField("collectionsScroll", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(view, 128f);
                    Paint(); Capture("osu-collection");
                    if (dpi == 96)
                    {
                        var page = new VersionPage();
                        using var http = new HttpClient(page);
                        view.BeatmapUpdates = new(http);
                        Capture("version-queued");
                        for (int i = 0; i < 250 && !page.Requested; i++) { Paint(); Thread.Sleep(10); }
                        Capture("version-checking");
                        page.Reply.SetResult(Convert.ToHexString(System.Security.Cryptography.MD5.HashData(
                            File.ReadAllBytes(Path.Combine(paths[0], "map.osu")))));
                        for (int i = 0; i < 250 && typeof(EditorView).GetProperty("SelectedVersions", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view) is null; i++)
                        { Paint(); Thread.Sleep(10); }
                        Capture("version-matched");
                        view.PointerDown(size.Item1 - 80, 286, 0, false, false);
                        view.PointerUp(size.Item1 - 80, 286, 0);
                        for (int i = 0; i < 250 && !view.DiscardConfirmationVisible; i++)
                        {
                            Paint();
                            if ((bool)typeof(EditorView).GetProperty("ShowUpdateButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!)
                            {
                                Capture("beatmap-updates");
                                view.PointerDown(size.Item1 - 220, 325, 0, false, false);
                                view.PointerUp(size.Item1 - 220, 325, 0);
                            }
                            Thread.Sleep(10);
                        }
                        if (!view.DiscardConfirmationVisible) throw new InvalidOperationException("Missing difficulty update confirmation.");
                        Capture("confirm-updates");
                        view.KeyDown(27, false, false);
                        page.Throttle = true;
                        Paint();
                        view.PointerDown(size.Item1 - 80, 286, 0, false, false);
                        view.PointerUp(size.Item1 - 80, 286, 0);
                        for (int i = 0; i < 250 && view.BeatmapUpdates.Pause is null; i++) { Paint(); Thread.Sleep(10); }
                        if (view.BeatmapUpdates.Pause is not { Status: 429 }) throw new InvalidOperationException("Missing Library request pause.");
                        Paint(); Capture("version-paused");
                        settings.CheckBeatmapUpdates = false;
                        Paint(); Capture("version-disabled");
                        settings.CheckBeatmapUpdates = true;
                        view.BeatmapUpdates = null;
                        Paint();
                    }
                    view.PointerDown(40, 244, 0, false, false); view.PointerUp(40, 244, 0); Wait(2); Capture("recent");
                    Invoke("SwitchLibraryCategory", true, false, false, null!); Wait(2); Capture("my-maps");
                    view.PointerDown(320, size.Item1 < 1188 ? 222 : 190, 2, false, false);
                    Capture("source-menu"); view.KeyDown(27, false, false);
                    Invoke("ConfirmLibrarySetDeletion", map); Wait(2);
                    if (!view.DiscardConfirmationVisible || view.ErrorVisible) throw new InvalidOperationException("Source deletion prompt did not open.");
                    Capture("delete-set"); view.KeyDown(27, false, false);
                    if (view.DiscardConfirmationVisible || !File.Exists(map.Path)) throw new InvalidOperationException("Cancelling source deletion changed the set.");
                    if (dpi == 96 && size.Item1 == 1440)
                    {
                        Invoke("SwitchLibraryCategory", false, true, false, null!); Wait(0);
                        Invoke("SwitchLibraryCategory", false, false, false, "practice"); Wait(3);
                        Invoke("SwitchLibraryCategory", false, false, false, "reference"); Wait(3);
                        view.SaveLibraryMemory(); view.CompleteLibraryCacheWrites(); view.StopFileMonitoring(); view.CloseLibrary();
                        view = new EditorView(false); view.InitializeLibrary(true, settings);
                        Cached(3, "fa-reference");
                        Invoke("SwitchLibraryCategory", false, false, false, "practice"); Cached(3, "fa-practice");
                        Invoke("SwitchLibraryCategory", false, false, false, imported.Id); Cached(1, "osu");
                        Invoke("SwitchLibraryCategory", false, false, true, null!); Cached(2, "recent");
                        Invoke("SwitchLibraryCategory", false, true, false, null!); Cached(0, "favourites");
                        Invoke("SwitchLibraryCategory", false, false, false, null!); Cached(6, "songs");
                        Invoke("SwitchLibraryCategory", true, false, false, null!); Cached(2, "my-maps");
                    }

                    settings.MapperUsernames = [];
                    Invoke("InvalidateLibraryOrganization", false); Wait(0); Capture("my-maps-setup");
                    view.PointerDown(250, 254, 0, false, false); view.PointerUp(250, 254, 0); Paint();
                    if (!(bool)typeof(EditorView).GetField("librarySettingsOpen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!)
                        throw new InvalidOperationException("My Maps setup must open Settings on the first click.");
                    view.Wheel(view.SettingsBounds.Right - 60, view.SettingsBounds.Y + 200, -12000, false);
                    Paint(); Capture("library-settings");
                    view.KeyDown(27, false, false); settings.MapperUsernames = ["Alice"];
                }
                finally { view.CloseLibrary(); }

                void Cached(int count, string name)
                {
                    if (view.LibrarySetTotal != count || typeof(EditorView).GetField("libraryBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view) is not LibraryBrowser { IsPreview: true })
                        throw new InvalidOperationException("Library category did not restore its independent cache: " + name);
                    Capture("category-restart-" + name); Wait(count);
                }

                void CaptureProgress()
                {
                    string[] names = ["scanTask", "libraryScanProgress", "ratingTask", "libraryRatingKey", "libraryRatingCompleted", "libraryRatingTotal", "libraryNotice"];
                    var fields = names.Select(name => typeof(EditorView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!).ToArray();
                    var saved = fields.Select(field => field.GetValue(view)).ToArray();
                    var browser = (LibraryBrowser?)typeof(EditorView).GetField("libraryBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view);
                    try
                    {
                        fields[0].SetValue(view, new TaskCompletionSource<(LibraryDatabase, LibraryScan)>().Task);
                        fields[1].SetValue(view, new LibraryScanProgress(6454, 6210, 0));
                        fields[2].SetValue(view, new TaskCompletionSource<(long, Dictionary<string, double?>)>().Task);
                        fields[3].SetValue(view, browser?.Selected?.Key);
                        fields[4].SetValue(view, 12); fields[5].SetValue(view, 33);
                        Capture("background-progress");
                    }
                    finally { for (int i = 0; i < fields.Length; i++) fields[i].SetValue(view, saved[i]); }
                }
                void ClickOrder(string field)
                {
                    var bounds = (Rect)typeof(EditorView).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                    float x = bounds.X + bounds.Width / 2, y = bounds.Y + bounds.Height / 2;
                    view.PointerDown(x, y, 0, false, false); view.PointerUp(x, y, 0); Paint();
                }
                void Invoke(string name, params object[] values) => typeof(EditorView).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view, values);
                void Paint() { canvas.Begin(); view.Render(canvas, size.Item1, size.Item2); canvas.End(); }
                void Wait(int count)
                {
                    for (int i = 0; i < 1000; i++) { Paint(); if (i > 40 && !view.LibraryLoading && view.LibrarySetTotal == count) return; Thread.Sleep(10); }
                    throw new InvalidOperationException("Library organization native rendering did not settle.");
                }
                void Capture(string name)
                {
                    canvas.Begin(); view.Render(canvas, size.Item1, size.Item2);
                    canvas.End(capture: () =>
                    {
                        var frame = canvas.CapturePixels();
                        using var writer = new BinaryWriter(File.Create(Path.Combine(folder, $"{name}-{locale}-{size.Item1}-{dpi}.bmp")));
                        writer.Write((ushort)0x4D42); writer.Write(54 + frame.Pixels.Length); writer.Write(0); writer.Write(54);
                        writer.Write(40); writer.Write(frame.Width); writer.Write(-frame.Height); writer.Write((ushort)1); writer.Write((ushort)32);
                        writer.Write(0); writer.Write(frame.Pixels.Length); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(frame.Pixels);
                    });
                }
            }
            AppLog.Write("Library organization native rendering passed: groups, sort, collections and recent visits at two sizes and three DPI values in English and Chinese.");
        }
        finally { L.SetLanguage(language); }
    }
    private sealed class VersionPage : HttpMessageHandler
    {
        public volatile bool Requested, Throttle;
        public TaskCompletionSource<string> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Throttle) return new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests);
            string hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            if (!Requested) { Requested = true; hash = await Reply.Task.WaitAsync(cancellationToken); }
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent($$"""<script id="json-beatmapset">{"id":456,"beatmaps":[{"id":123,"checksum":"{{hash}}"}]}</script>""")
            };
        }
    }

    private static void WriteOsuCollectionFixture(string root, string directory)
    {
        string path = Path.Combine(directory, "map.osu");
        File.WriteAllText(Path.Combine(directory, "other.osu"), File.ReadAllText(path).Replace("Version:Rain", "Version:Uncollected difficulty"));
        string hash = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(File.ReadAllBytes(path)));
        using (var writer = new BinaryWriter(File.Create(Path.Combine(root, "collection.db"))))
        {
            writer.Write(20260924); writer.Write(1); writer.Write((byte)0x0b); writer.Write("osu! practice");
            writer.Write(1); writer.Write((byte)0x0b); writer.Write(hash);
        }
        using (var writer = new BinaryWriter(File.Create(Path.Combine(root, "osu!.db"))))
        {
            writer.Write(20260924); Zero(4 + 1 + 8); Write(""); writer.Write(1);
            for (int i = 0; i < 7; i++) Write("");
            Write(hash); Write("map.osu"); Zero(1 + 6 + 8 + 16 + 8);
            for (int i = 0; i < 4; i++) writer.Write(0);
            Zero(12); writer.Write(0); Zero(12 + 4 + 2 + 4 + 1);
            Write(""); Write(""); Zero(2); Write(""); Zero(1 + 8 + 1); Write(Path.GetFileName(directory));
            Zero(8 + 5 + 4 + 1 + 4);
            void Zero(int count) => writer.Write(new byte[count]);
            void Write(string value) { writer.Write((byte)0x0b); writer.Write(value); }
        }
    }

}
