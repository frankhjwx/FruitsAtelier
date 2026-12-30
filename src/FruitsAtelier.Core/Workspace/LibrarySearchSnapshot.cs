using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace FruitsAtelier.Core;

public sealed record LibrarySetRow(int Index, string Key, LibraryMap Map, int Count, bool? InSongs = null, int MissingCount = 0, string? Header = null,
    [property: System.Text.Json.Serialization.JsonIgnore] IReadOnlyList<LibraryMap>? DifficultyPreview = null,
    bool? HasOnlineDifficulties = null)
{
    // Keep the exact filtered membership with the live card so checks never borrow the paging connection.
    [System.Text.Json.Serialization.JsonIgnore] public IReadOnlyList<LibraryMap>? VersionSources { get; init; }
}

// A disk-backed result index keeps random scrolling independent of library size.
// Callers serialize access on a worker; no query or disposal belongs on the UI thread.
public sealed class LibrarySearchSnapshot : IDisposable
{
    private readonly SqliteConnection db;
    private readonly string catalogPath;
    private readonly bool projectsOnly, favouritesOnly;
    private readonly bool includeProjectDifficulties;
    private readonly HashSet<string>? creators;
    private readonly string songs;
    private sealed record ProjectListing(IReadOnlyList<LibraryMap> Maps, bool? InSongs, LibraryMap Representative);
    private readonly Dictionary<string, ProjectListing> projectDetails = new(WorkspaceSynchronization.Paths);
    private readonly Dictionary<string, Task<WorkspaceSyncScan?>> discoveries = new(WorkspaceSynchronization.Paths);
    private readonly CancellationTokenSource discoveryCancellation = new();
    private readonly SemaphoreSlim discoveryQueue = new(1);
    private long discoveryRevision, cachedDiscoveryRevision;
    public long DiscoveryRevision => Interlocked.Read(ref discoveryRevision);
    private readonly object lifetimeGate = new();
    private bool disposed;
    public void CancelReferenceDiscovery()
    {
        lock (lifetimeGate) if (!disposed) discoveryCancellation.Cancel();
    }
    public int Count { get; private set; }
    public int SetCount { get; }
    public int FirstMapIndex { get; private set; }
    public IReadOnlyList<int> HeaderIndices { get; private set; } = [];
    private bool orderingPrepared;
    internal LibrarySearchSnapshot(SqliteConnection connection, string songs, string query, bool projectsOnly, IReadOnlyCollection<string>? favourites, LibraryOrganization? organization)
    {
        this.projectsOnly = projectsOnly;
        creators = organization?.Creators is { } names ? new(names, StringComparer.Ordinal) : null;
        favouritesOnly = favourites is not null;
        includeProjectDifficulties = projectsOnly || favouritesOnly || creators is not null || organization?.DifficultyPaths is null;
        this.songs = songs;
        catalogPath = connection.DataSource;
        connection.Dispose();
        db = new SqliteConnection("Data Source=:memory:;Pooling=False");
        try
        {
            db.Open();
            using var attachment = Attach();
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA temp_store=FILE; PRAGMA cache_size=-8192; PRAGMA temp.cache_size=-8192; "
                + "CREATE TEMP TABLE matches(path TEXT PRIMARY KEY,groupKey TEXT,title TEXT,project TEXT) WITHOUT ROWID;";
            command.ExecuteNonQuery();
            if (creators is not null)
            {
                db.CreateFunction<string?, bool>("is_my_mapper", creator => creator is not null && creators.Contains(creator));
                db.CreateFunction<string, string>("search_metadata", data =>
                {
                    var map = JsonSerializer.Deserialize<LibraryMap>(data)!;
                    return LibraryDatabase.Normalize(string.Join(" ", map.Title, map.TitleUnicode, map.Artist, map.ArtistUnicode, map.Creator, map.Difficulty, map.Tags, map.Source));
                });
                // Saved difficulties supply current mapper metadata for their associated source sets.
                command.CommandText = "CREATE TEMP VIEW maps AS SELECT * FROM catalog.maps m WHERE NOT EXISTS(SELECT 1 FROM catalog.project_difficulty_metadata d WHERE d.source=m.path) "
                    + "UNION ALL SELECT path,project,stamp,size,data,search_metadata(data) FROM catalog.project_difficulty_metadata";
                command.ExecuteNonQuery();
            }
            string project = "(SELECT p.project FROM project_sources p WHERE p.source=json_extract(m.data,'$.Directory') ORDER BY p.project LIMIT 1)";
            if (organization?.Creators is not null)
                project = $"coalesce((SELECT d.project FROM project_difficulty_metadata d WHERE d.path=m.path),{project})";
            var favouriteKeys = new HashSet<string>(favourites ?? [], WorkspaceSynchronization.Paths);
            db.CreateFunction<string?, string?, bool>("is_favourite", (directory, projectPath) =>
                directory is not null && favouriteKeys.Contains(directory) || projectPath is not null && favouriteKeys.Contains(projectPath));
            string key = favouritesOnly ? $"coalesce({project},json_extract(m.data,'$.Directory'))" : projectsOnly ? project : "json_extract(m.data,'$.Directory')";
            if (organization?.Creators is not null) key = $"coalesce({project},json_extract(m.data,'$.Directory'))";
            string nativeScope = creators is null ? "" : " OR m.path IN (SELECT path FROM project_difficulty_metadata)";
            var words = LibraryDatabase.Normalize(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            bool indexedSearch = words.Length > 0 && creators is null;
            string prefix = "", source = "maps m";
            if (indexedSearch)
            {
                // Materialize paths from the covering index before reading JSON and project associations.
                // My Maps uses saved difficulty metadata through its separate maps view.
                string predicates = string.Join(" AND ", Enumerable.Range(0, words.Length).Select(i => $"instr(search,$q{i})>0"));
                prefix = $"WITH candidates AS MATERIALIZED (SELECT path FROM catalog.maps INDEXED BY maps_search WHERE (root=$r OR root IN (SELECT path FROM external_sources)) AND {predicates}) ";
                source = "candidates c JOIN maps m ON m.path=c.path";
            }
            command.CommandText = prefix + $"INSERT INTO matches SELECT m.path,{key},json_extract(m.data,'$.Title'),{project} FROM {source} WHERE (m.root=$r OR m.root IN (SELECT path FROM external_sources){nativeScope})";
            command.Parameters.AddWithValue("$r", songs);
            if (organization?.Creators is not null)
            {
                command.CommandText += " AND is_my_mapper(json_extract(m.data,'$.Creator'))";
            }
            for (int i = 0; i < words.Length; i++)
            {
                if (!indexedSearch) command.CommandText += $" AND instr(m.search,$q{i})>0";
                command.Parameters.AddWithValue("$q" + i, words[i]);
            }
            if (organization?.DifficultyPaths is { } paths)
            {
                var membership = new HashSet<string>(paths, WorkspaceSynchronization.Paths);
                db.CreateFunction<string?, bool>("in_osu_collection", path => path is not null && membership.Contains(path));
                command.CommandText += " AND m.root=$r AND in_osu_collection(m.path)";
            }
            if (favouritesOnly) command.CommandText += $" AND is_favourite(json_extract(m.data,'$.Directory'),{project})";
            if (projectsOnly) command.CommandText += $" AND {project} IS NOT NULL";
            command.ExecuteNonQuery();
            command.Parameters.Clear();
            command.CommandText = "CREATE INDEX temp.matches_group ON matches(groupKey,path); "
                + "CREATE TEMP TABLE sets(position INTEGER PRIMARY KEY,groupKey TEXT,firstPath TEXT,title TEXT,project TEXT,count INTEGER); "
                + "INSERT INTO sets(groupKey,firstPath,title,project,count) SELECT groupKey,min(path),min(title),min(project),count(*) FROM matches GROUP BY groupKey ORDER BY min(title) COLLATE NOCASE,min(path); "
                + "CREATE UNIQUE INDEX temp.sets_key ON sets(groupKey);";
            command.ExecuteNonQuery();
            if (projectsOnly || favouritesOnly)
            {
                db.CreateFunction<string, bool>("matches_name", name => words.All(word => LibraryDatabase.Normalize(name).Contains(word)));
                command.CommandText = "INSERT INTO sets(groupKey,firstPath,title,project,count) SELECT p.path,p.path,coalesce(json_extract(pm.data,'$.Title'),p.name),p.path,1 FROM projects p LEFT JOIN project_metadata pm ON pm.project=p.path WHERE NOT EXISTS(SELECT 1 FROM sets s WHERE s.groupKey=p.path) AND matches_name(name) ORDER BY p.name COLLATE NOCASE,p.path";
                if (favouritesOnly) command.CommandText = command.CommandText.Replace("ORDER BY p.name", "AND is_favourite(NULL,p.path) ORDER BY p.name");
                command.ExecuteNonQuery();
            }
            command.Parameters.Clear(); command.CommandText = "SELECT count(*) FROM sets";
            SetCount = Convert.ToInt32(command.ExecuteScalar());
            BuildListing(organization ?? new());
            ReadLayout();
        }
        catch { db.Dispose(); throw; }
    }
    public void Reorganize(LibraryOrganization options)
    {
        BuildListing(options);
        ReadLayout();
    }
    private void ReadLayout()
    {
        using var command = db.CreateCommand();
        command.CommandText = "SELECT count(*) FROM listing"; Count = Convert.ToInt32(command.ExecuteScalar());
        command.CommandText = "SELECT coalesce(min(position)-1,-1) FROM listing WHERE header IS NULL";
        FirstMapIndex = Convert.ToInt32(command.ExecuteScalar());
        command.CommandText = "SELECT position-1 FROM listing WHERE header IS NOT NULL ORDER BY position";
        var headers = new List<int>();
        using (var reader = command.ExecuteReader()) while (reader.Read()) headers.Add(reader.GetInt32(0));
        HeaderIndices = headers;
    }
    private void BuildListing(LibraryOrganization options)
    {
        var visits = options.Visits ?? new Dictionary<string, long>();
        var collapsed = new HashSet<string>(options.Collapsed ?? []);
        var expanded = new HashSet<string>(options.Expanded ?? []);
        var today = (options.Today ?? DateTime.Today).Date;
        db.CreateFunction<string?, string?, long>("visited", (directory, project) => Math.Max(
            directory is null ? 0 : visits.GetValueOrDefault(directory), project is null ? 0 : visits.GetValueOrDefault(project)));
        db.CreateFunction<string?, string>("initial", value =>
        {
            if (string.IsNullOrWhiteSpace(value)) return "unknown";
            char first = LibraryDatabase.Normalize(value.Trim())[0];
            return char.IsAsciiDigit(first) ? "0–9" : char.IsAsciiLetter(first) ? char.ToUpperInvariant(first).ToString() : "#";
        });
        db.CreateFunction<long, string>("date_group", ticks =>
        {
            if (ticks <= 0 || ticks > DateTime.MaxValue.Ticks) return "unknown";
            int days = (today - new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().Date).Days;
            return days <= 0 ? "0" : days == 1 ? "1" : days < 7 ? "2" : days < 30 ? "3" : "4";
        });
        db.CreateFunction<string, bool>("is_collapsed", key => options.CollapseByDefault ? !expanded.Contains(key) : collapsed.Contains(key));
        using var command = db.CreateCommand();
        if (!orderingPrepared)
        {
        command.CommandText = "CREATE TEMP TABLE ordered AS SELECT s.*,coalesce(json_extract(coalesce(m.data,pm.data),'$.Artist'),'') artist, "
            + "coalesce(json_extract(coalesce(m.data,pm.data),'$.Creator'),'') creator,json_extract(coalesce(m.data,pm.data),'$.Mode') mode, "
            + "coalesce(sd.ticks,(SELECT min(stamp) FROM maps d WHERE json_extract(d.data,'$.Directory') COLLATE NOCASE=json_extract(m.data,'$.Directory')),json_extract(pm.data,'$.DateAddedUtcTicks'),0) added, "
            + "visited(json_extract(m.data,'$.Directory'),s.project) visit FROM sets s LEFT JOIN maps m ON m.path=s.firstPath LEFT JOIN project_metadata pm ON pm.project=s.project LEFT JOIN source_dates sd ON sd.directory=json_extract(m.data,'$.Directory');";
        command.ExecuteNonQuery();
        }
        string sort = options.Sort switch { LibraryOrder.Artist => "artist", LibraryOrder.Creator => "creator", LibraryOrder.Mode => "mode", LibraryOrder.DateAdded => "added", LibraryOrder.RecentVisited => "visit", _ => "title" };
        string grouping = options.Group switch
        {
            LibraryGrouping.Title => "initial(title)", LibraryGrouping.Artist => "initial(artist)", LibraryGrouping.Creator => "initial(creator)",
            LibraryGrouping.Mode => "CASE mode WHEN 0 THEN 'standard' WHEN 2 THEN 'catch' ELSE 'unknown' END",
            LibraryGrouping.DateAdded => "date_group(added)", LibraryGrouping.RecentVisited => "date_group(visit)", _ => "''"
        };
        string direction = options.Descending ? " DESC" : " ASC";
        command.CommandText = (orderingPrepared ? "DROP TABLE listing; " : "ALTER TABLE ordered ADD COLUMN bucket TEXT; ") + "UPDATE ordered SET bucket=" + grouping + "; "
            + "CREATE TEMP TABLE listing(position INTEGER PRIMARY KEY,groupKey TEXT,firstPath TEXT,title TEXT,project TEXT,count INTEGER,header TEXT);";
        command.ExecuteNonQuery();
        string fields = "groupKey,firstPath,title,project,count";
        if (options.Group == LibraryGrouping.None)
            command.CommandText = $"INSERT INTO listing({fields},header) SELECT {fields},NULL FROM ordered ORDER BY {sort} IS NULL,{sort} COLLATE NOCASE{direction},title COLLATE NOCASE,groupKey";
        else
            command.CommandText = $"INSERT INTO listing({fields},header) SELECT groupKey,firstPath,title,project,count,header FROM ("
                + "SELECT '@group:'||bucket groupKey,'' firstPath,'' title,NULL project,count(*) count,bucket header,bucket,0 kind,NULL sortValue FROM ordered GROUP BY bucket "
                + $"UNION ALL SELECT {fields},NULL header,bucket,1 kind,{sort} sortValue FROM ordered WHERE NOT is_collapsed(bucket)) "
                + $"ORDER BY bucket='unknown',bucket COLLATE NOCASE,kind,sortValue IS NULL,sortValue COLLATE NOCASE{direction},title COLLATE NOCASE,groupKey";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE UNIQUE INDEX temp.listing_key ON listing(groupKey)"; command.ExecuteNonQuery();
        orderingPrepared = true;
    }

    public int FindIndex(string? key)
    {
        if (key is null) return -1;
        using var command = db.CreateCommand();
        command.CommandText = "SELECT position-1 FROM listing WHERE groupKey=$k"; command.Parameters.AddWithValue("$k", key);
        return command.ExecuteScalar() is long index ? (int)index : -1;
    }
    public IReadOnlyList<LibrarySetRow> Page(int start, int count = 64)
    {
        using var attachment = Attach();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT s.position-1,s.groupKey,s.firstPath,s.title,s.project,s.count,coalesce(m.data,pm.data),s.header FROM listing s LEFT JOIN maps m ON m.path=s.firstPath LEFT JOIN project_metadata pm ON pm.project=s.project WHERE s.position BETWEEN $a AND $b ORDER BY s.position";
        command.Parameters.AddWithValue("$a", start + 1); command.Parameters.AddWithValue("$b", start + Math.Clamp(count, 1, 128));
        return ReadRows(command);
    }
    public LibrarySetRow? FindSelection(string? key)
    {
        if (key is null) return null;
        using var attachment = Attach();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT -1,s.groupKey,s.firstPath,s.title,s.project,s.count,coalesce(m.data,pm.data),NULL FROM sets s LEFT JOIN maps m ON m.path=s.firstPath LEFT JOIN project_metadata pm ON pm.project=s.project WHERE s.groupKey=$key";
        command.Parameters.AddWithValue("$key", key);
        return ReadRows(command).FirstOrDefault();
    }
    private IReadOnlyList<LibrarySetRow> ReadRows(SqliteCommand command)
    {
        var rows = new List<LibrarySetRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (!reader.IsDBNull(7))
            {
                var empty = new LibraryMap("", "", "", "", "", "", "", "", "", "", "", "");
                rows.Add(new(reader.GetInt32(0), reader.GetString(1), empty, reader.GetInt32(5), Header: reader.GetString(7)));
                continue;
            }
            string? project = reader.IsDBNull(4) ? null : reader.GetString(4);
            var map = reader.IsDBNull(6) ? new LibraryMap(reader.GetString(2), reader.GetString(1), reader.GetString(3), "", "", "", "", "", "", "", "", "", project)
                : JsonSerializer.Deserialize<LibraryMap>(reader.GetString(6))! with { ProjectPath = project };
            int difficultyCount = reader.GetInt32(5);
            WorkspaceManifest? manifest = null;
            if (project is not null)
                lock (WorkspaceProject.Gate) manifest = WorkspaceProject.ReadManifest(project, includeSync: false);
            ProjectListing? details = includeProjectDifficulties && manifest is not null ? ProjectDifficulties(project!, map, manifest) : null;
            if (details is not null) { difficultyCount = details.Maps.Count; map = details.Representative; }
            bool? inSongs = string.IsNullOrWhiteSpace(songs) ? null
                : manifest is not null
                    ? WorkspaceProject.HasExistingSongsFile(manifest, songs)
                    : ExistsInSongs(map.Path);
            string key = reader.GetString(1);
            // Seed the detail pane from the same filtered membership as the card, including local-only rows.
            IReadOnlyList<LibraryMap> sources = details?.Maps ?? (difficultyCount > 1 ? CardDifficulties(key, project) : [map]);
            bool online = sources.Any(d => d.CanCheckOnline);
            rows.Add(new(reader.GetInt32(0), key, map, difficultyCount, details?.InSongs ?? inSongs, details?.Maps.Count(d => d.ExternalMissing) ?? 0,
                DifficultyPreview: sources.Count <= 128 ? sources : sources.Take(128).ToArray(), HasOnlineDifficulties: online) { VersionSources = sources });
        }
        return rows;
    }
    private IReadOnlyList<LibraryMap> CardDifficulties(string key, string? project)
    {
        using var command = db.CreateCommand();
        command.CommandText = "SELECT m.data FROM matches s JOIN maps m ON m.path=s.path WHERE s.groupKey=$key ORDER BY s.path";
        command.Parameters.AddWithValue("$key", key);
        var rows = new List<LibraryMap>();
        using var reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(JsonSerializer.Deserialize<LibraryMap>(reader.GetString(0))! with { ProjectPath = project });
        return rows;
    }
    private bool ExistsInSongs(string? path)
        => path is not null && WorkspaceProject.Within(songs, path) && File.Exists(path);
    public IReadOnlyList<LibraryMap> Difficulties(LibrarySetRow set, int start, int count = 64)
    {
        using var attachment = Attach();
        if (includeProjectDifficulties && set.Map.ProjectPath is { } project)
        {
            return ProjectDifficulties(project, set.Map).Maps.Skip(Math.Max(0, start)).Take(Math.Clamp(count, 1, 128)).ToArray();
        }
        using var command = db.CreateCommand();
        command.CommandText = "SELECT m.data FROM matches s JOIN maps m ON m.path=s.path WHERE s.groupKey=$k ORDER BY s.path LIMIT $n OFFSET $s";
        command.Parameters.AddWithValue("$k", set.Key); command.Parameters.AddWithValue("$n", Math.Clamp(count, 1, 128)); command.Parameters.AddWithValue("$s", Math.Max(0, start));
        var result = new List<LibraryMap>();
        using var reader = command.ExecuteReader();
        while (reader.Read()) result.Add(JsonSerializer.Deserialize<LibraryMap>(reader.GetString(0))! with { ProjectPath = set.Map.ProjectPath });
        if (result.Count == 0 && start == 0) result.Add(set.Map);
        return result;
    }

    private ProjectListing ProjectDifficulties(string project, LibraryMap fallback, WorkspaceManifest? manifest = null)
    {
        long revision = DiscoveryRevision;
        if (cachedDiscoveryRevision != revision) { projectDetails.Clear(); cachedDiscoveryRevision = revision; }
        if (projectDetails.TryGetValue(project, out var cached)) return cached;
        if (manifest is null)
            lock (WorkspaceProject.Gate) manifest = WorkspaceProject.ReadManifest(project, includeSync: false);
        var targets = manifest.Difficulties.ToDictionary(d => d.Id, WorkspaceSynchronization.Target);
        var folders = targets.Values.OfType<string>().Select(p => Path.GetDirectoryName(p)!).ToHashSet(WorkspaceSynchronization.Paths);
        if (manifest.SongsRoot is { } root && manifest.SourceDirectory is { } relative) folders.Add(Path.Combine(root, relative));
        if (manifest.ExternalSourceDirectory is { } external) folders.Add(external);
        var missing = new HashSet<Guid>();
        bool searching = false;
        if (manifest.Difficulties.Any(WorkspaceSynchronization.NeedsReferenceSearch))
        {
            if (!discoveries.TryGetValue(project, out var task))
            {
                // Reference discovery must never be a prerequisite for showing indexed rows.
                // Retiring a search cancels its queued scans rather than accumulating work.
                var cancellation = discoveryCancellation.Token;
                task = Task.Run(async () =>
                {
                    bool entered = false;
                    try
                    {
                        await discoveryQueue.WaitAsync(cancellation); entered = true;
                        cancellation.ThrowIfCancellationRequested();
                        WorkspaceManifest baseline;
                        lock (WorkspaceProject.Gate) baseline = WorkspaceProject.ReadManifest(project);
                        return WorkspaceSynchronization.Scan(new(project, baseline, new BeatmapProject()), songs, searchMissing: true, cancellation: cancellation);
                    }
                    catch (Exception e) when (e is OperationCanceledException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return null; }
                    finally { if (entered) discoveryQueue.Release(); }
                });
                discoveries[project] = task;
                _ = task.ContinueWith(_ => Interlocked.Increment(ref discoveryRevision), TaskScheduler.Default);
            }
            searching = !task.IsCompleted;
            var scan = task.IsCompletedSuccessfully ? task.Result : null;
            if (scan is not null) foreach (var status in scan.Difficulties)
            {
                if (status.State is WorkspaceSyncState.Missing or WorkspaceSyncState.Ambiguous
                    || status.State == WorkspaceSyncState.Duplicate && targets[status.DifficultyId] is { } absent && !File.Exists(absent))
                    missing.Add(status.DifficultyId);
                if (status.State != WorkspaceSyncState.Duplicate && status.Candidate is { } candidate)
                {
                    targets[status.DifficultyId] = candidate.Path;
                    folders.Add(Path.GetDirectoryName(candidate.Path)!);
                }
            }
        }
        var live = new Dictionary<string, LibraryMap>(WorkspaceSynchronization.Paths);
        foreach (string folder in folders)
        {
            using var lookup = db.CreateCommand();
            lookup.CommandText = "SELECT data FROM maps WHERE json_extract(data,'$.Directory') COLLATE NOCASE=$d";
            lookup.Parameters.AddWithValue("$d", folder);
            using var reader = lookup.ExecuteReader();
            while (reader.Read())
            {
                var map = JsonSerializer.Deserialize<LibraryMap>(reader.GetString(0))!;
                if (WorkspaceSynchronization.Paths.Equals(map.Directory, folder) && File.Exists(map.Path)) live[map.Path] = map;
            }
        }
        var entries = new List<LibraryMap>();
        var authored = new Dictionary<string, LibraryMap>(WorkspaceSynchronization.Paths);
        if (creators is not null)
        {
            using var lookup = db.CreateCommand();
            lookup.CommandText = "SELECT path,data FROM project_difficulty_metadata WHERE project=$p";
            lookup.Parameters.AddWithValue("$p", project);
            using var reader = lookup.ExecuteReader();
            while (reader.Read()) authored[reader.GetString(0)] = JsonSerializer.Deserialize<LibraryMap>(reader.GetString(1))!;
        }
        var representative = (live.Values.OrderBy(m => m.Path, WorkspaceSynchronization.Paths).FirstOrDefault() ?? fallback) with { ProjectPath = project };
        foreach (var difficulty in manifest.Difficulties)
        {
            if (Path.GetFileName(difficulty.File) != difficulty.File || !difficulty.File.EndsWith(".catchdiff", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(FruitsAtelier.Localization.Strings.Get("project.invalid"));
            var metadata = targets[difficulty.Id] is { } target && live.Remove(target, out var map) ? map : fallback;
            if (creators is not null)
            {
                if (!authored.TryGetValue(Path.Combine(project, difficulty.File), out metadata)) continue;
                if (!creators.Contains(metadata.Creator)) continue;
            }
            entries.Add(metadata with { Path = Path.Combine(project, difficulty.File), Directory = project,
                Difficulty = difficulty.Name, ProjectPath = project, ExternalMissing = missing.Contains(difficulty.Id),
                LinkedOsuPath = difficulty.FaOnly ? null : WorkspaceSynchronization.Target(difficulty),
                ReferenceSearching = searching && WorkspaceSynchronization.NeedsReferenceSearch(difficulty) });
        }
        entries.AddRange(live.Values.OrderBy(m => m.Path, WorkspaceSynchronization.Paths).Select(m => m with { ProjectPath = project }));
        if (creators is not null)
        {
            entries.RemoveAll(m => !creators.Contains(m.Creator));
            representative = entries.FirstOrDefault() ?? fallback;
        }
        if (projectDetails.Count >= 128) projectDetails.Remove(projectDetails.Keys.First());
        bool? inSongs = string.IsNullOrWhiteSpace(songs) ? null : targets.Values.OfType<string>()
            .Concat(live.Keys).Any(p => WorkspaceProject.Within(songs, p) && File.Exists(p));
        var listing = new ProjectListing(entries, inSongs, representative);
        projectDetails[project] = listing;
        return listing;
    }
    private IDisposable Attach()
    {
        using var command = db.CreateCommand();
        command.CommandText = "ATTACH DATABASE $p AS catalog";
        command.Parameters.AddWithValue("$p", catalogPath); command.ExecuteNonQuery();
        return new Attachment(db);
    }
    private sealed class Attachment(SqliteConnection db) : IDisposable
    {
        public void Dispose()
        {
            using var command = db.CreateCommand(); command.CommandText = "DETACH DATABASE catalog"; command.ExecuteNonQuery();
        }
    }
    public void Dispose()
    {
        lock (lifetimeGate)
        {
            if (disposed) return;
            disposed = true;
            discoveryCancellation.Cancel(); db.Dispose();
            _ = Task.WhenAll(discoveries.Values).ContinueWith(t =>
            { _ = t.Exception; discoveryQueue.Dispose(); discoveryCancellation.Dispose(); }, TaskScheduler.Default);
        }
    }
}
