using FruitsAtelier.App.Platform;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const string MultiSearchKey = "multiview:search";

    private sealed class MultiLibrary
    {
        public bool Visible, Descending;
        public string Query = "", Category = "library.all";
        public LibraryGrouping Group;
        public LibraryOrder Sort;
        public readonly HashSet<string> Expanded = [];
        public Rect Categories, Results, Details, Cancel;
        public Action<float>? Scroll;
        public int CategoryOffset, ResultOffset, DetailOffset;
        public int CategoryRows, ResultRows, DetailRows;
        public LibraryMap? Selected;
        public Rect SelectedBounds;
        public LibraryBrowser? Browser;
        public Task<LibraryBrowser>? Search;
        public long Revision = -1;
        public int Change, Running;
        public long After;
        public bool Busy => Visible && (Search is not null || After > 0 || Browser?.Loading == true);

        public void Refresh(bool reset = true, bool typing = false)
        {
            Scroll = null;
            Change++;
            After = Environment.TickCount64 + (typing ? 110 : 0);
            if (reset) ResultOffset = 0;
            Selected = null;
            DetailOffset = 0;
            Browser?.Retire();
            Browser = null;
        }

        public void Retire()
        {
            Browser?.Retire();
            if (Search is { } task) _ = task.ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) t.Result.Retire();
                else _ = t.Exception;
            }, TaskScheduler.Default);
        }
    }

    private void OpenMultiLibrary(MultiviewState state)
    {
        if (state.Loading is not null || state.ExternalLoad is not null) return;
        Pause(false);
        state.Error = "";
        var picker = state.Library;
        picker.Visible = true;
        if (libraryDatabase is null && libraryStartupTask is null && scanTask is null) StartLibraryScan();
        if (picker.Browser is null) picker.Refresh();
        SelectInput(MultiSearchKey, picker.Query);
        hits.Clear();
    }

    private static void CancelExternalLoad(MultiviewState state)
    {
        if (state.ExternalLoad is { } job) _ = job.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        state.ExternalLoad = null;
    }

    private void CloseMultiLibrary(MultiviewState state)
    {
        CancelExternalLoad(state);
        state.Library.Visible = false;
        state.Library.Scroll = null;
        state.Error = "";
        textSelecting = false;
        contextItems.Clear();
        hits.Clear();
    }

    private void PumpMultiSearch(MultiviewState state)
    {
        var p = state.Library;
        if (p.Search is { IsCompleted: true } task)
        {
            p.Search = null;
            try
            {
                var result = task.GetAwaiter().GetResult();
                if (p.Running == p.Change) p.Browser = result;
                else result.Retire();
            }
            catch (Exception e) { if (p.Running == p.Change) state.Error = e.Message; }
        }
        if (libraryDatabase is not { } db)
        {
            if (libraryStartupTask is null && scanTask is null) { state.Error = libraryError; p.After = 0; }
            return;
        }
        if (p.Revision != db.Revision && p.After == 0 && scanTask is null && state.ExternalLoad is null)
            p.Refresh(reset: false);
        if (p.After > 0 && p.Search is null && Environment.TickCount64 >= p.After)
        {
            p.After = 0;
            p.Revision = db.Revision;
            p.Running = p.Change;
            string query = p.Query;
            string? collection = p.Category.StartsWith("library.", StringComparison.Ordinal) ? null : p.Category;
            var filter = LibraryCategoryKeys(collection, p.Category == "library.recentVisited", p.Category == "library.favourites");
            var organization = MakeLibraryOrganization(p.Group, p.Sort, p.Descending, p.Expanded, collection, p.Category == "library.myMaps");
            state.Error = "";
            p.Search = Task.Run(() => LibraryBrowser.Create(db, query, false, null, null, 0, filter, organization));
        }
        p.Browser?.Pump();
    }

    private void LoadMultiMap(MultiviewState state, LibraryMap map, LibraryMap[]? alternatives = null)
    {
        if (state.ExternalLoad is not null || map.Mode != 2) return;
        if (state.External is { } current && MatchesSource(current.Source!, map))
        {
            CloseMultiLibrary(state);
            return;
        }
        var browser = state.Library.Browser;
        var row = browser?.Selected;
        if (alternatives is null && (browser is null || row is null)) return;
        bool compensation = compensateTinyDroplets;
        state.Error = "";
        var settings = LibrarySettings;
        var retained = state.Retained.FirstOrDefault(l => MatchesSource(l.Source!, map));
        var snapshot = retained?.Map.DeepClone();
        string? localProject = WorkspaceSession?.Directory;
        var localSources = difficulties.Select(d => Path.GetDirectoryName(d.History.Document.SourcePath))
            .OfType<string>().ToHashSet(WorkspaceSynchronization.Paths);
        // A library result may predate a workspace save. Resolve the selected file without importing its set on preview.
        state.ExternalLoad = Task.Run(() =>
        {
            var maps = alternatives ?? browser!.ReadDifficulties(row!).Where(m => m.Mode == 2).ToArray();
            if (retained is not null)
                return new MultiLane(retained.Session)
                {
                    Source = retained.Source, SourceHash = retained.SourceHash, Alternatives = maps,
                    Scene = PrepareMultiScene(snapshot!, compensation)
                };
            var (source, faOnly) = ResolveMultiSource(map, settings);
            if (source.ProjectPath is not null && WorkspaceSynchronization.Paths.Equals(source.ProjectPath, localProject)
                || localSources.Contains(map.Directory) || source.LinkedOsuPath is { } path && localSources.Contains(Path.GetDirectoryName(path)!))
                throw new InvalidOperationException(L.Get("library.sourceAlreadyLinked", localProject ?? map.Directory));
            string hash = WorkspaceProject.Hash(source.Path);
            var document = source.ProjectPath is not null ? ProjectSerializer.ReadFile(source.Path) : OsuBeatmapReader.ReadFile(source.Path);
            if (source.ProjectPath is null) LibraryOperations.ApplyImportDropletDefaults(document, settings);
            var session = new DifficultySession(new ProjectDifficulty { Name = source.Difficulty, Document = document, FaOnly = faOnly });
            return new MultiLane(session)
            {
                Source = source, SourceHash = hash, Alternatives = maps,
                Scene = PrepareMultiScene(session.History.Document.DeepClone(), compensation)
            };
        });
    }

    private void MultiText(MultiviewState state, string text)
    {
        var picker = state.Library;
        if (!picker.Visible || state.ExternalLoad is not null || contextItems.Count > 0) return;
        picker.Query = InsertInput(MultiSearchKey, picker.Query, text.ReplaceLineEndings(" "), 4096);
        picker.Refresh(typing: true);
    }

    private void DrawMultiLibrary(ICanvas c, MultiviewState state)
    {
        PumpMultiSearch(state);
        var p = state.Library;
        var browser = p.Browser;
        hits.Clear();
        c.Fill(new(0, 0, width, height), 0, opacity: .63f);
        float w = Math.Min(1060, width - 48), h = Math.Min(676, height - 48);
        var r = new Rect((width - w) / 2, (height - h) / 2, w, h);
        c.Fill(r, Panel, 9); c.Stroke(r, Grid, 1, 9);
        c.Text(L.Get("library.title") + "   /   " + L.Get("multiview.cross"), r.X + 18, r.Y + 16, 16, Foreground, w - 90, true);
        Button(c, new(r.Right - 47, r.Y + 10, 32, 30), "×", () => CloseMultiLibrary(state));
        float toolbar = r.Y + 54;
        float controlWidth = Math.Min(202, w * .225f);
        var field = new Rect(r.X + 16, toolbar, w - 2 * controlWidth - 94, 34);
        c.Fill(field, Background, 4); c.Stroke(field, Accent, radius: 4);
        if (p.Query.Length == 0) c.Text(L.Get("library.search"), field.X + 12, field.Y + 8, 13, Muted, field.Width - 36);
        DrawInputText(c, new(field.X + 7, field.Y + 2, field.Width - 36, 30), p.Query, 14, true, MultiSearchKey);
        hits.Add(new(field, () => FocusInput(MultiSearchKey, p.Query, mouseX), true));
        if (p.Query.Length > 0) Button(c, new(field.Right - 29, toolbar + 2, 27, 30), "×",
            () => { p.Query = ""; SelectInput(MultiSearchKey, ""); p.Refresh(); });
        var group = new Rect(field.Right + 10, toolbar, controlWidth, 34);
        var sort = group with { X = group.Right + 8 };
        LibraryChoice(c, group, L.Get("library.groupBy", L.Get("library.group." + p.Group)), () => MultiOrderMenu(p, group, true));
        LibraryChoice(c, sort, L.Get("library.sortBy", L.Get("library.order." + p.Sort)), () => MultiOrderMenu(p, sort, false));
        Button(c, new(sort.Right + 7, toolbar, 37, 34), p.Descending ? "↓" : "↑",
            () => { p.Descending = !p.Descending; p.Refresh(); }, true, fontSize: 16);
        float y = toolbar + 50;
        float body = r.Bottom - y - 59;
        float sidebar = Math.Min(196, w * .218f);
        p.Categories = new(r.X + 16, y, sidebar, body);
        p.Details = new(r.Right - 16 - w * .27f, y, w * .27f, body);
        p.Results = new(p.Categories.Right + 14, y, p.Details.X - p.Categories.Right - 28, body);
        DrawMultiCategories(c, p);
        DrawMultiResults(c, p);
        DrawMultiDetails(c, p);
        bool loading = state.ExternalLoad is not null || p.Search is not null || p.After != 0;
        string? error = state.Error.Length > 0 ? state.Error : browser?.Error;
        c.Text(error ?? (loading ? L.Get("browser.loading") : L.Get("library.results", browser?.SetCount ?? 0)),
            r.X + 18, r.Bottom - 37, 12, error is not null ? Error : Muted, w - 340);
        p.Cancel = new(r.Right - 310, r.Bottom - 46, 103, 32);
        Button(c, p.Cancel, L.Get("browser.cancel"), () => CloseMultiLibrary(state));
        Button(c, new(r.Right - 202, r.Bottom - 46, 186, 32), L.Get("multiview.load"),
            () => { if (p.Selected is { } map) LoadMultiMap(state, map); }, true, p.Selected is not null && !loading);
    }

    private void MultiOrderMenu(MultiLibrary p, Rect bounds, bool group)
        => ShowLibraryOrderMenu(bounds, group, p.Group, p.Sort,
            value => { p.Group = value; p.Expanded.Clear(); p.Refresh(); },
            value => { p.Sort = value; p.Refresh(); });

    private void DrawMultiCategories(ICanvas c, MultiLibrary p)
    {
        var r = p.Categories;
        var sets = libraryMemory.Collections;
        var osu = osuCollections is { Available: true } ? osuCollections.Collections : [];
        string[] basic = ["library.all", "library.myMaps", "library.favourites", "library.recentVisited"];
        int size = basic.Length + 1 + sets.Count + (osu.Count > 0 ? 1 + osu.Count : 0);
        p.CategoryRows = Math.Max(1, (int)(r.Height / 32));
        p.CategoryOffset = Math.Clamp(p.CategoryOffset, 0, Math.Max(0, size - p.CategoryRows));
        for (int j = 0; j < p.CategoryRows && j + p.CategoryOffset < size; j++)
        {
            int i = j + p.CategoryOffset;
            var row = new Rect(r.X, r.Y + j * 32, r.Width - 6, 30);
            int k = i - basic.Length - 1;
            if (i == basic.Length || k == sets.Count)
            {
                c.Text(L.Get(i == basic.Length ? "library.collections" : "library.osuCollections"),
                    row.X + 6, row.Y + 8, 12, Muted, row.Width - 10, true);
                continue;
            }
            var (id, label) = i < basic.Length ? (basic[i], L.Get(basic[i]))
                : k < sets.Count ? (sets[k].Id, sets[k].Name)
                : (osu[k - sets.Count - 1].Id, osu[k - sets.Count - 1].Name);
            Button(c, row, label, () => { p.Category = id; p.Expanded.Clear(); p.Refresh(); }, p.Category == id);
        }
        MultiScroll(c, p, r, size, p.CategoryRows, p.CategoryOffset, x => p.CategoryOffset = x);
    }

    private void DrawMultiResults(ICanvas c, MultiLibrary p)
    {
        var r = p.Results;
        var browser = p.Browser;
        p.ResultRows = Math.Max(1, (int)(r.Height / 62));
        if (browser is null || browser.Count == 0)
        {
            string key = browser is null ? "browser.loading" : p.Category == "library.myMaps" && !(LibrarySettings.MapperUsernames?.Any(name => !string.IsNullOrWhiteSpace(name)) ?? false)
                ? "library.myMapsSetup" : "library.empty";
            c.Text(L.Get(key), r.X + 5, r.Y + 10, 12, Muted, r.Width - 10);
            return;
        }
        p.ResultOffset = Math.Clamp(p.ResultOffset, 0, Math.Max(0, browser.Count - p.ResultRows));
        browser.RequestVisible(p.ResultOffset, Math.Min(browser.Count - 1, p.ResultOffset + p.ResultRows));
        for (int j = 0; j < p.ResultRows; j++)
        {
            if (browser.Get(p.ResultOffset + j) is not { } result) continue;
            var row = new Rect(r.X, r.Y + j * 62, r.Width - 9, 57);
            if (result.Header is { } header)
            {
                c.Fill(row, Surface, 5);
                Button(c, row, (p.Expanded.Contains(header) ? "▾ " : "▸ ") + L.Get("library.groupCount",
                    LibraryGroupLabel(p.Group, header), result.Count), () =>
                {
                    if (!p.Expanded.Add(header)) p.Expanded.Remove(header);
                    p.Refresh(reset: false);
                });
                continue;
            }
            var map = result.Map;
            bool current = browser.Selected?.Key == result.Key;
            c.Fill(row, current ? SelectedSurface : row.Contains(mouseX, mouseY) ? HoverSurface : Surface, 5);
            if (current) c.Stroke(row, Accent, radius: 5);
            float x = row.X + 10;
            if (!string.IsNullOrWhiteSpace(map.Background) && row.Width > 280)
            { c.Thumbnail(map.Background, new(x, row.Y + 5, 62, 47)); x += 72; }
            c.Text(DisplayMetadata(map.Title, map.TitleUnicode), x, row.Y + 7, 14, Foreground, row.Right - x - 8, true);
            c.Text(L.Get("library.artistMapper", DisplayMetadata(map.Artist, map.ArtistUnicode), map.Creator),
                x, row.Y + 31, 12, Muted, row.Right - x - 8);
            hits.Add(new(row, () => { browser.Select(result); p.Selected = null; p.DetailOffset = 0; }, true));
        }
        MultiScroll(c, p, r, browser.Count, p.ResultRows, p.ResultOffset, x => p.ResultOffset = x);
    }

    private void DrawMultiDetails(ICanvas c, MultiLibrary p)
    {
        var r = p.Details;
        var browser = p.Browser;
        p.SelectedBounds = default;
        if (browser?.Selected is not { Header: null } set) return;
        c.Text(L.Get("library.diffCount", set.Count), r.X + 5, r.Y + 5, 13, Foreground, r.Width - 12, true);
        p.DetailRows = Math.Max(1, (int)((r.Height - 32) / 36));
        p.DetailOffset = Math.Clamp(p.DetailOffset, 0, Math.Max(0, set.Count - p.DetailRows));
        browser.RequestDetails(p.DetailOffset);
        for (int j = 0; j < p.DetailRows && p.DetailOffset + j < set.Count; j++)
        {
            if (browser.Detail(p.DetailOffset + j) is not { } map) continue;
            var row = new Rect(r.X, r.Y + 32 + j * 36, r.Width - 7, 33);
            bool enabled = map.Mode == 2;
            if (enabled) p.Selected ??= map;
            if (map == p.Selected) p.SelectedBounds = row;
            Button(c, row, enabled ? map.Difficulty : L.Get("sync.readOnlyMode", map.Mode) + " · " + map.Difficulty,
                () => p.Selected = map, map == p.Selected, enabled);
        }
        MultiScroll(c, p, r, set.Count, p.DetailRows, p.DetailOffset, x => p.DetailOffset = x);
    }

    private void MultiScroll(ICanvas c, MultiLibrary picker, Rect r, int total, int rows, int offset, Action<int> move)
    {
        if (total <= rows) return;
        float thumb = Math.Max(16, rows * r.Height / total);
        float y = r.Y + (r.Height - thumb) * offset / (total - rows);
        c.Fill(new(r.Right - 4, r.Y, 3, r.Height), Grid, 2);
        c.Fill(new(r.Right - 5, y, 5, thumb), Muted, 2);
        hits.Add(new(new Rect(r.Right - 9, r.Y, 10, r.Height), () =>
        {
            float grab = mouseY >= y && mouseY <= y + thumb ? mouseY - y : thumb / 2;
            picker.Scroll = pointer => move((int)Math.Round(
                Math.Clamp((pointer - r.Y - grab) / (r.Height - thumb), 0, 1) * (total - rows)));
            picker.Scroll(mouseY);
        }, true));
    }
}
