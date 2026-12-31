using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

internal sealed class LibraryBrowser
{
    internal const int PageSize = 64, PageLimit = 8;
    private readonly LibrarySearchSnapshot? snapshot;
    private readonly LibraryDatabase? database;
    private long catalogRevision;
    private readonly string query = "";
    private readonly bool projects;
    private readonly HashSet<string>? filter;
    private readonly Dictionary<string, long> visits = [];
    private readonly HashSet<string>? difficultyPaths;
    private readonly HashSet<string>? creators;
    private readonly int[] headers;
    private bool retiringForReorder, transferred, retired;
    private Task<LibraryBrowser>? reorderTask;
    private readonly object gate = new();
    private readonly Dictionary<int, IReadOnlyList<LibrarySetRow>> pages = [];
    private int firstVisible, direction = 1;
    private volatile int requestedPage;
    private Task<(int Start, IReadOnlyList<LibrarySetRow> Rows)>? pageTask;
    private sealed record RankedDetails(string Key, LibraryMap[] Maps, Dictionary<string, double?> Ratings);
    private RankedDetails? rankedDetails;
    private Task<(string Key, int Start, IReadOnlyList<LibraryMap> Rows)>? detailTask;
    private Task<(long Revision, int Epoch, RankedDetails Ranking)>? rankingTask;
    private Task<(string Key, int Start, IReadOnlyList<LibraryMap> Rows)>? previewDetailsTask;
    private string? previewDetailsRequested;
    private int requestedDetailStart;
    private int ratingEpoch;
    private string? ratingKey;
    private int activeRatingEpoch, ratingCompleted, ratingTotal;
    public (int Completed, int Total)? RatingProgress => rankingTask is not null && ratingKey == Selected?.Key && activeRatingEpoch == ratingEpoch
        ? (Volatile.Read(ref ratingCompleted), Volatile.Read(ref ratingTotal)) : null;
    private bool metadataRefresh;
    private readonly System.Collections.Concurrent.ConcurrentQueue<(string Key, int Epoch, string Path, double? Stars)> ratingUpdates = new();
    private readonly Dictionary<string, double?> currentRatings = new(WorkspaceSynchronization.Paths);
    public void SuspendRatings() { Interlocked.Increment(ref ratingEpoch); }
    public void RetainDetails(LibraryBrowser? previous)
    {
        if (previous is null || Selected?.Key != previous.detailKey || previous.details.Count == 0) return;
        detailKey = previous.detailKey; detailStart = previous.detailStart; details = previous.details;
    }
    private Task<(long Revision, List<LibrarySetRow> Rows)>? discoveryTask;
    private long discoveryRevision;
    private string? detailKey;
    private int detailStart;
    private IReadOnlyList<LibraryMap> details = [];
    public int Count { get; }
    public int SetCount { get; }
    public int TopIndex { get; private set; }
    public LibrarySetRow? Selected { get; private set; }
    public bool Loading => pageTask is not null || detailTask is not null || previewDetailsTask is not null || rankingTask is not null || discoveryTask is not null;
    public int CachedRows => pages.Values.Sum(page => page.Count);
    public string? Error { get; private set; }

    internal sealed record SavedPage(int Start, LibrarySetRow[] Rows);
    internal sealed record SavedView(int Count, int SetCount, int[] Headers, SavedPage[] Pages,
        LibrarySetRow? Selected, string? DetailKey, int DetailStart, LibraryMap[] Details);
    public long ContentRevision { get; private set; }
    public bool IsPreview => snapshot is null;
    private LibraryBrowser(SavedView saved)
    {
        Count = saved.Count; SetCount = saved.SetCount; headers = saved.Headers;
        foreach (var page in saved.Pages) AddPage(page.Start, page.Rows);
        Selected = saved.Selected; detailKey = saved.DetailKey; detailStart = saved.DetailStart; details = saved.Details;
        TopIndex = -1;
    }
    public static LibraryBrowser Restore(SavedView saved)
    {
        if (saved is null || saved.Headers is null || saved.Pages is null || saved.Details is null
            || saved.Count < 0 || saved.SetCount < 0 || saved.Pages.Length > PageLimit || saved.Details.Length > 128
            || saved.Headers.Any(i => i < 0 || i >= saved.Count)
            || !saved.Headers.SequenceEqual(saved.Headers.Distinct().Order())
            || saved.Pages.Any(p => p is null || p.Rows is null || p.Start < 0 || p.Start % PageSize != 0 || p.Rows.Length > PageSize
                || p.Rows.Where((r, i) => r is null || r.Index != p.Start + i || r.Index >= saved.Count || r.Map is null).Any()))
            throw new System.IO.InvalidDataException("Invalid Library preview.");
        return new(saved);
    }
    public SavedView? SaveView() => snapshot is null || retired || retiringForReorder ? null
        : new(Count, SetCount, headers, pages.Select(p => new SavedPage(p.Key, p.Value.ToArray())).ToArray(),
            Selected, detailKey, detailStart, details.ToArray());

    private LibraryBrowser(LibrarySearchSnapshot snapshot, LibraryDatabase database, string query, bool projects,
        IReadOnlyCollection<string>? filter, LibraryOrganization? organization)
    {
        this.snapshot = snapshot; this.database = database; this.query = query; this.projects = projects;
        Count = snapshot.Count; SetCount = snapshot.SetCount;
        headers = snapshot.HeaderIndices.ToArray();
        this.filter = filter is null ? null : new(filter, WorkspaceSynchronization.Paths);
        difficultyPaths = organization?.DifficultyPaths is { } paths ? new(paths, WorkspaceSynchronization.Paths) : null;
        creators = organization?.Creators is { } names ? new(names, StringComparer.Ordinal) : null;
        visits = new(organization?.Visits ?? new Dictionary<string, long>(), WorkspaceSynchronization.Paths);
    }
    public static LibraryBrowser Create(LibraryDatabase db, string query, bool projects, string? selected, string? top, float offset,
        IReadOnlyCollection<string>? favourites = null, LibraryOrganization? organization = null)
    {
        // A scan can commit while the snapshot is being built. Only its starting revision is safe to reuse.
        long revision = db.Revision;
        var snapshot = db.SearchSnapshot(query, projects, favourites, organization);
        try
        {
            var browser = Prepare(snapshot, db, query, projects, selected, top, offset, favourites, organization);
            browser.catalogRevision = revision;
            return browser;
        }
        catch { snapshot.Dispose(); throw; }
    }
    private static LibraryBrowser Prepare(LibrarySearchSnapshot snapshot, LibraryDatabase db, string query, bool projects,
        string? selected, string? top, float offset, IReadOnlyCollection<string>? filter, LibraryOrganization? organization)
    {
        int topIndex = snapshot.FindIndex(top), selectedIndex = snapshot.FindIndex(selected);
        var result = new LibraryBrowser(snapshot, db, query, projects, filter, organization) { TopIndex = topIndex };
        int first = topIndex >= 0 ? topIndex : result.IndexAtOffset(offset);
        result.AddPage(first / PageSize * PageSize, snapshot.Page(first / PageSize * PageSize));
        // Publish both sides of a page boundary together, including after an index refresh.
        int nextPage = (first / PageSize + 1) * PageSize;
        if (nextPage < result.Count && result.OffsetOf(nextPage) - result.OffsetOf(first) <= 16)
            result.AddPage(nextPage, snapshot.Page(nextPage));
        if (selectedIndex < 0) selectedIndex = snapshot.FirstMapIndex;
        if (selectedIndex >= 0 && result.Get(selectedIndex) is null)
            result.AddPage(selectedIndex / PageSize * PageSize, snapshot.Page(selectedIndex / PageSize * PageSize));
        result.Selected = selectedIndex >= 0 ? result.Get(selectedIndex) : snapshot.FindSelection(selected);
        if (result.Selected is { } initial)
        {
            result.detailKey = initial.Key;
            result.details = initial.DifficultyPreview ?? snapshot.Difficulties(initial, 0, 128);
        }
        return result;
    }
    public bool CanReorder(LibraryDatabase db, string query, bool projects, IReadOnlyCollection<string>? filter, LibraryOrganization organization)
        => snapshot is not null && !retired && !retiringForReorder && ReferenceEquals(database, db) && catalogRevision == db.Revision && this.query == query && this.projects == projects
            && (this.filter is null ? filter is null : filter is not null && this.filter.SetEquals(filter))
            && (difficultyPaths is null ? organization.DifficultyPaths is null : organization.DifficultyPaths is not null && difficultyPaths.SetEquals(organization.DifficultyPaths))
            && (creators is null ? organization.Creators is null : organization.Creators is not null && creators.SetEquals(organization.Creators))
            && visits.Count == (organization.Visits?.Count ?? 0) && visits.All(p => organization.Visits?.GetValueOrDefault(p.Key) == p.Value);
    public Task<LibraryBrowser> Reorder(LibraryOrganization organization, string? selected, string? top, float offset)
    {
        if (snapshot is null || database is null) throw new InvalidOperationException();
        retiringForReorder = true;
        var pending = new Task?[] { pageTask, detailTask, previewDetailsTask, rankingTask, discoveryTask }.OfType<Task>().ToArray();
        return reorderTask = Task.Run(async () =>
        {
            try { await Task.WhenAll(pending); }
            catch { /* A failed page does not prevent rebuilding the result ordering. */ }
            lock (gate)
            {
                snapshot.Reorganize(organization);
                var next = Prepare(snapshot, database, query, projects, selected, top, offset, filter, organization);
                next.catalogRevision = catalogRevision;
                transferred = true;
                return next;
            }
        });
    }
    public float Extent => OffsetOf(Count);
    public float OffsetOf(int index)
    {
        int lo = 0, hi = headers.Length;
        while (lo < hi) { int mid = (lo + hi) / 2; if (headers[mid] < index) lo = mid + 1; else hi = mid; }
        return index - lo * (1 - 30f / 86);
    }
    public int IndexAtOffset(float offset)
    {
        int lo = 0, hi = Count;
        while (lo < hi) { int mid = (lo + hi) / 2; if (OffsetOf(mid + 1) <= offset) lo = mid + 1; else hi = mid; }
        return Math.Clamp(lo, 0, Math.Max(0, Count - 1));
    }
    public LibrarySetRow? Get(int index)
    {
        if (!pages.TryGetValue(index / PageSize * PageSize, out var rows)) return null;
        int within = index % PageSize;
        return within >= 0 && within < rows.Count ? rows[within] : null;
    }
    private void AddPage(int start, IReadOnlyList<LibrarySetRow> rows)
    {
        if (pages.ContainsKey(start)) return;
        if (pages.Count >= PageLimit) pages.Remove(pages.Keys.MaxBy(page => Math.Abs(page - firstVisible)));
        pages[start] = rows; ContentRevision++;
    }
    public void Select(LibrarySetRow row)
    {
        if (row.Header is not null) return;
        if (Selected?.Key != row.Key)
        {
            SuspendRatings(); currentRatings.Clear();
            detailKey = row.Key; detailStart = requestedDetailStart = 0;
            details = row.DifficultyPreview ?? [];
        }
        Selected = row; ContentRevision++;
    }
    public bool SelectKey(string key)
    {
        if (Selected?.Key == key) return true;
        var row = pages.Values.SelectMany(page => page).FirstOrDefault(row => row.Header is null && row.Key == key);
        if (row is not null) { Select(row); return true; }
        SuspendRatings();
        Selected = null;
        ContentRevision++;
        return false;
    }
    public void Pump()
    {
        if (retired) return;
        if (previewDetailsTask is { IsCompleted: true })
        {
            try
            {
                var result = previewDetailsTask.GetAwaiter().GetResult();
                if (Selected?.Key == result.Key && Detail(result.Start) is null && result.Rows.Count > 0)
                { detailKey = result.Key; detailStart = result.Start; details = result.Rows; ContentRevision++; }
            }
            catch (Exception) { /* The indexed result remains authoritative when a source is unavailable. */ }
            previewDetailsTask = null;
        }
        if (snapshot is null || retiringForReorder) return;
        while (ratingUpdates.TryDequeue(out var update))
            if (update.Key == Selected?.Key && update.Epoch == ratingEpoch)
            { currentRatings[update.Path] = update.Stars; ContentRevision++; }
        if (pageTask is { IsCompleted: true })
        {
            try { var page = pageTask.GetAwaiter().GetResult(); AddPage(page.Start, page.Rows); }
            catch (Exception e) { Error = e.Message; }
            pageTask = null;
        }
        if (detailTask is { IsCompleted: true })
        {
            try
            {
                var page = detailTask.GetAwaiter().GetResult();
                if (Selected?.Key == page.Key)
                {
                    detailKey = page.Key; detailStart = page.Start;
                    details = rankedDetails is { } ranked && ranked.Key == page.Key
                        ? ranked.Maps.Skip(page.Start).Take(128).ToArray() : page.Rows;
                    ContentRevision++;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Error = e.Message; }
            detailTask = null;
        }
        if (rankingTask is { IsCompleted: true })
        {
            try
            {
                var result = rankingTask.GetAwaiter().GetResult();
                if (Selected?.Key == result.Ranking.Key && snapshot.DiscoveryRevision == result.Revision && result.Epoch == ratingEpoch)
                {
                    rankedDetails = result.Ranking; detailKey = rankedDetails.Key; detailStart = requestedDetailStart;
                    details = rankedDetails.Maps.Skip(detailStart).Take(128).ToArray(); ContentRevision++;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Error = e.Message; }
            rankingTask = null;
        }
        if (discoveryTask is { IsCompleted: true })
        {
            try
            {
                var update = discoveryTask.GetAwaiter().GetResult(); discoveryRevision = update.Revision;
                foreach (var row in update.Rows)
                {
                    if (row.Index >= 0 && Get(row.Index) is { } current && Searching(current))
                    {
                        int start = row.Index / PageSize * PageSize;
                        var page = pages[start].ToArray();
                        page[row.Index - start] = row;
                        pages[start] = page;
                        ContentRevision++;
                    }
                    if (Selected?.Key != row.Key) continue;
                    Selected = row;
                    rankedDetails = null; metadataRefresh = true; SuspendRatings(); ContentRevision++;
                    if (row.DifficultyPreview is { } preview) { detailKey = row.Key; detailStart = 0; details = preview; }
                }
            }
            catch (Exception e) { Error = e.Message; discoveryRevision = snapshot.DiscoveryRevision; }
            discoveryTask = null;
        }
        if (discoveryTask is null && pageTask is null && detailTask is null && snapshot.DiscoveryRevision != discoveryRevision)
        {
            long revision = snapshot.DiscoveryRevision;
            // An individual reference search must not block scrolling by rereading every cached page.
            var pending = pages.Values.SelectMany(page => page).Where(Searching).ToList();
            if (Selected is { } selected && Searching(selected) && !pending.Any(row => row.Key == selected.Key))
                pending.Add(selected);
            discoveryTask = Task.Run(() =>
            {
                var rows = new List<LibrarySetRow>();
                foreach (var row in pending)
                {
                    lock (gate)
                    {
                        var refreshed = row.Index < 0 ? snapshot.FindSelection(row.Key) : snapshot.Page(row.Index, 1).FirstOrDefault();
                        if (refreshed is not null && !Searching(refreshed)) rows.Add(refreshed);
                    }
                }
                return (revision, rows);
            });
        }

        static bool Searching(LibrarySetRow row) => row.VersionSources?.Any(map => map.ReferenceSearching) == true;
    }
    public void RequestVisible(int first, int last)
    {
        if (snapshot is null || retired || retiringForReorder || Count == 0) return;
        if (first != firstVisible) direction = first > firstVisible ? 1 : -1;
        firstVisible = Math.Clamp(first, 0, Count - 1);
        int start = firstVisible / PageSize * PageSize;
        int end = Math.Clamp(last, firstVisible, Count - 1) / PageSize * PageSize;
        int page = start;
        while (page <= end && pages.ContainsKey(page)) page += PageSize;
        // Only local metadata reads ahead. Website checks use the visible rows and their own preload limit.
        if (page > end) page = direction > 0 ? end + PageSize : start - PageSize;
        if (page < 0 || page >= Count || pages.ContainsKey(page)) return;
        requestedPage = page;
        pageTask ??= Task.Run(() =>
        {
            lock (gate)
            {
                // The viewport may have moved while another reader held this snapshot.
                int requested = requestedPage;
                return (requested, snapshot.Page(requested));
            }
        });
    }
    public IReadOnlyList<LibraryMap> VersionSources(LibrarySetRow set, bool includeStandard)
        => IsPreview ? ReadPreviewDetails(set, 0, includeStandard, set.Count) : set.VersionSources ?? [set.Map];

    internal IReadOnlyList<LibraryMap> ReadDifficulties(LibrarySetRow set)
    {
        var maps = new List<LibraryMap>();
        lock (gate)
        {
            if (snapshot is null || retired || retiringForReorder) throw new OperationCanceledException();
            for (int offset = 0; offset < set.Count; offset += 128)
                maps.AddRange(snapshot.Difficulties(set, offset, 128));
        }
        return maps;
    }
    public LibraryMap? Detail(int index)
        => Selected?.Key == detailKey && index >= detailStart && index < detailStart + details.Count ? details[index - detailStart] : null;
    public bool TryGetDetailRating(string path, out double? stars)
    {
        stars = null;
        return Selected?.Key == rankedDetails?.Key && rankedDetails is not null && rankedDetails.Ratings.TryGetValue(path, out stars)
            || currentRatings.TryGetValue(path, out stars);
    }
    public void RequestDetails(int first, Func<LibraryMap, double?>? calculateRating = null, bool includeStandard = true, bool allowSourcePreview = true)
    {
        if (allowSourcePreview && snapshot is null && !retired && Selected is { } selected && Detail(first) is null && previewDetailsTask is null && previewDetailsRequested != selected.Key)
        {
            previewDetailsRequested = selected.Key;
            int page = Math.Max(0, first) / PageSize * PageSize;
            // Startup previews must not wait for the catalog scan or its workspace gate.
            previewDetailsTask = Task.Run(() => (selected.Key, page, ReadPreviewDetails(selected, page, includeStandard)));
        }
        if (snapshot is null || retired || retiringForReorder || Selected is not { } set) return;
        int start = requestedDetailStart = Math.Max(0, first) / PageSize * PageSize;
        if (rankedDetails is { } cached && cached.Key == set.Key)
        {
            if (detailKey != set.Key || detailStart != start)
            { detailKey = set.Key; detailStart = start; details = cached.Maps.Skip(start).Take(128).ToArray(); ContentRevision++; }
            return;
        }
        if (detailTask is null && (detailKey != set.Key || detailStart != start || details.Count == 0 || metadataRefresh))
        {
            metadataRefresh = false;
            detailTask = Task.Run(() => { lock (gate) return (set.Key, start, snapshot.Difficulties(set, start, 128)); });
        }
        if (calculateRating is null || rankingTask is not null) return;
        long revision = snapshot.DiscoveryRevision;
        int epoch = activeRatingEpoch = ratingEpoch;
        ratingKey = set.Key; ratingCompleted = 0; ratingTotal = set.Count;
        rankingTask = Task.Run(() =>
        {
            var maps = ReadDifficulties(set);
            Volatile.Write(ref ratingTotal, maps.Count);
            var ratings = new Dictionary<string, double?>(WorkspaceSynchronization.Paths);
            // Rating work must not hold the snapshot gate: metadata pages remain usable while stars are cold.
            foreach (var map in maps.Skip(start).Concat(maps.Take(start)))
            {
                if (retired || retiringForReorder || Selected?.Key != set.Key || snapshot.DiscoveryRevision != revision || epoch != ratingEpoch)
                    throw new OperationCanceledException();
                ratings[map.Path] = calculateRating(map);
                ratingUpdates.Enqueue((set.Key, epoch, map.Path, ratings[map.Path]));
                Interlocked.Increment(ref ratingCompleted);
            }
            if (epoch != ratingEpoch) throw new OperationCanceledException();
            var sorted = maps.OrderByDescending(m => ratings[m.Path] ?? double.NegativeInfinity)
                .ThenBy(m => m.Difficulty, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Path, StringComparer.OrdinalIgnoreCase).ToArray();
            return (revision, epoch, new RankedDetails(set.Key, sorted, ratings));
        });
    }

    private static IReadOnlyList<LibraryMap> ReadPreviewDetails(LibrarySetRow set, int start, bool includeStandard, int count = 128)
    {
        var map = set.Map;
        if (map.ProjectPath is { } project)
        {
            var manifest = WorkspaceProject.ReadManifest(project, includeSync: false);
            return manifest.Difficulties.Where(d => Path.GetFileName(d.File) == d.File && d.File.EndsWith(".catchdiff", StringComparison.OrdinalIgnoreCase))
                .Skip(start).Take(count).Select(d => map with
                {
                    Path = Path.Combine(project, d.File), Directory = project, Difficulty = d.Name,
                    // The card's representative ID may belong to a different difficulty.
                    BeatmapId = 0, BeatmapSetId = 0,
                    LinkedOsuPath = d.FaOnly ? null : WorkspaceSynchronization.Target(d)
                }).ToArray();
        }
        return Directory.EnumerateFiles(map.Directory, "*.osu").Order(WorkspaceSynchronization.Paths)
            .Select(LibraryDatabase.ReadMetadata).OfType<LibraryMap>().Where(d => includeStandard || d.Mode == 2)
            .Skip(start).Take(count).ToArray();
    }

    public void Retire()
    {
        if (retired) return;
        retired = true;
        if (transferred || snapshot is null) return;
        if (reorderTask is null) snapshot.CancelReferenceDiscovery();
        var pending = new Task?[] { pageTask, detailTask, previewDetailsTask, rankingTask, discoveryTask, reorderTask }.OfType<Task>().ToArray();
        _ = Task.Run(async () =>
        {
            try { await Task.WhenAll(pending); }
            catch { /* Disposal must also release snapshots after a failed page read. */ }
            finally { lock (gate) if (!transferred) snapshot.Dispose(); }
        });
    }
}
