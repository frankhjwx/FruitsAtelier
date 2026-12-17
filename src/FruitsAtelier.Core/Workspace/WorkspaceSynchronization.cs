using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Core;

public sealed class WorkspaceSyncBaseline
{
    public string Path { get; set; } = "";
    public string Text { get; set; } = "";
    public string Authoring { get; set; } = "";
    public List<Guid> ObjectSources { get; set; } = [];
    public string? AudioHash { get; set; }
    public string? AuthoringAudioHash { get; set; }
    public List<string> PreviousPaths { get; set; } = [];
    public List<string> LocalOverrides { get; set; } = [];
    public List<WorkspaceRetainedObjects> RetainedObjects { get; set; } = [];
    public bool RetainedObjectsRecorded { get; set; }
}

public sealed record WorkspaceRetainedObjects(List<Guid> Sources, List<string> ExternalLines);

public enum WorkspaceSyncState { Local, Current, Changed, Missing, Unavailable, Ambiguous, Duplicate, NeedsBaseline, AudioMissing }
public sealed record WorkspaceSyncCandidate(string Path, string Hash, string Text, MapDocument Document);
public sealed record WorkspaceSyncStatus(Guid DifficultyId, WorkspaceSyncState State, WorkspaceSyncCandidate? Candidate,
    IReadOnlyList<string> Candidates, string? Detail = null);
public sealed record WorkspaceSyncScan(IReadOnlyList<WorkspaceSyncStatus> Difficulties, IReadOnlyList<WorkspaceSyncCandidate> Additions);
public sealed record WorkspaceTimingShift(double OffsetMs, int Count, string LocalRemainder, string ExternalRemainder);
public sealed record WorkspaceSyncConflict(string Key, string Local, string External)
{
    public WorkspaceTimingShift? TimingShift { get; init; }
}

public sealed class WorkspaceMerge
{
    public bool NativeDifficulty { get; internal set; }
    public required MapDocument Local { get; init; }
    public required WorkspaceSyncCandidate External { get; init; }
    public required MapDocument Baseline { get; init; }
    public List<WorkspaceSyncConflict> Conflicts { get; } = [];
    internal Dictionary<string, string?> Fields { get; } = [];
    internal string? ExternalTiming { get; set; }
    public WorkspaceEventReview? EventReview { get; internal set; }
    internal bool Compensate { get; set; }
    internal List<(string Key, Guid[] Sources, string[] Lines)> Objects { get; } = [];
    internal HashSet<string> AutomaticObjects { get; } = [];
    internal Dictionary<string, EventHitsound[]> PreservedStreamSounds { get; } = [];
    internal HashSet<string> AuthoringReviewObjects { get; } = [];
    public bool RequiresAuthoringReview(string key) => AuthoringReviewObjects.Contains(key);
    public bool HasAutomaticObjectChanges => AutomaticObjects.Count > 0;
    public bool HasRedTimingChanges => WorkspaceTimingSynchronization.Text(Local.TimingPoints.Where(p => p.Uninherited), true)
        != WorkspaceTimingSynchronization.Text(External.Document.TimingPoints.Where(p => p.Uninherited), true);
    internal Dictionary<Guid, int> ExternalOrders { get; } = [];
    public IReadOnlyList<WorkspaceRetainedObjects> PreviouslyRetained { get; internal set; } = [];
    public HashSet<string> PreviouslyResolved { get; } = [];
    public bool CanExportLocalChanges { get; internal set; }
    public bool RequiresResolution => Conflicts.Any(c => !PreviouslyResolved.Contains(c.Key));
    internal Dictionary<string, string[]> ChangedBeforeLines { get; } = [];
    public bool WasPreviouslyRetained(string key) => ChangedBeforeLines.TryGetValue(key, out var before)
        && PreviouslyRetained.Any(p => p.ExternalLines.Intersect(before).Any());
    public IReadOnlySet<Guid> ConflictSources(string key, bool external)
    {
        if (NativeDifficulty && key == "$objects:native")
            return WorkspaceSynchronization.SourceIds(external ? External.Document : Local).Select(p => p.Id).ToHashSet();
        var group = Objects.FirstOrDefault(g => g.Key == key);
        if (group.Sources is null) return new HashSet<Guid>();
        if (!external) return group.Sources.ToHashSet();
        var lines = group.Lines.ToHashSet();
        var orders = WorkspaceSynchronization.ObjectLines(External.Text).Select((line, order) => (line, order))
            .Where(p => lines.Contains(p.line)).Select(p => p.order).ToHashSet();
        return WorkspaceSynchronization.SourceIds(External.Document).Where(p => orders.Contains(p.Order)).Select(p => p.Id).ToHashSet();
    }
}

public static partial class WorkspaceSynchronization
{
    public static bool IsMetadataField(string key) => key is "Metadata/Title" or "Metadata/TitleUnicode" or "Metadata/Artist"
        or "Metadata/ArtistUnicode" or "Metadata/Creator" or "Metadata/Version" or "Metadata/Source" or "Metadata/Tags"
        or "Metadata/BeatmapID" or "Metadata/BeatmapSetID";
    public static bool HasLocalChanges(WorkspaceDifficulty entry, MapDocument local, string directory)
        => entry.Sync is { } baseline && AuthoringChanged(local, ProjectSerializer.Read(baseline.Authoring, SnapshotPath(directory)));

    private static bool AuthoringChanged(MapDocument local, MapDocument original)
    {
        // Source discovery and audio duration refresh are not authoring edits.
        original.SourcePath = local.SourcePath;
        original.DurationMs = local.DurationMs;
        var normalized = local.DeepClone();
        WorkspaceTimingSynchronization.NormalizeDocument(normalized);
        WorkspaceTimingSynchronization.NormalizeDocument(original);
        if (HasFieldDifferences(normalized, original)) return true;
        // Parsed section ordering and numeric spelling are file context, not authoring edits.
        normalized.OriginalSections.Clear();
        normalized.OriginalSections.AddRange(original.OriginalSections);
        return !normalized.ContentEquals(original);
    }
    public static bool HasFieldDifferences(MapDocument local, MapDocument external)
    {
        var ours = Fields(local); var theirs = Fields(external);
        return ours.Keys.Union(theirs.Keys).Any(key => !FieldEquals(key, ours.GetValueOrDefault(key), theirs.GetValueOrDefault(key), local, external));
    }
    public static StringComparer Paths => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    public static string? Target(WorkspaceDifficulty entry) => entry.ExportTarget ?? entry.Source;
    public static bool NeedsReferenceSearch(WorkspaceDifficulty entry) =>
        !entry.FaOnly && Target(entry) is { } path && !File.Exists(path);
    public static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string SnapshotPath(string directory) => System.IO.Path.Combine(directory, "sync.catchdiff");

    public static WorkspaceSyncBaseline Capture(string path, MapDocument authoring, string directory,
        string? text = null, IReadOnlyList<Guid>? sources = null, WorkspaceSyncBaseline? previous = null)
    {
        if (text is null)
        {
            text = ReadStable(path).Text;
            if (authoring.ImportedContentHash is { } imported && Digest(text) != imported)
                throw new IOException(L.Get("library.exportConflict", path));
        }
        string? authoringAudioHash = StoreAudio(authoring.AudioPath, directory);
        var baseline = new WorkspaceSyncBaseline
        {
            Path = System.IO.Path.GetFullPath(path), Text = text,
            Authoring = ProjectSerializer.Serialize(authoring, SnapshotPath(directory)),
            ObjectSources = sources?.ToList() ?? SourceIds(authoring).OrderBy(p => p.Order).Select(p => p.Id).ToList(),
            AudioHash = StoreAudio(OsuBeatmapReader.Read(text, path).AudioPath, directory),
            AuthoringAudioHash = authoringAudioHash,
            RetainedObjectsRecorded = true,
            PreviousPaths = previous?.PreviousPaths.ToList() ?? []
        };
        if (previous is not null && !Paths.Equals(previous.Path, path) && !baseline.PreviousPaths.Contains(previous.Path, Paths))
            baseline.PreviousPaths.Add(previous.Path);
        return baseline;
    }

    public static WorkspaceSyncCandidate ReadStable(string path)
    {
        WorkspaceProject.RejectLinks(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > OsuBeatmapReader.MaximumFileBytes) throw new InvalidDataException(L.Get("core.reader.fileLimit"));
        using var bytes = new MemoryStream();
        byte[] buffer = new byte[81920];
        int count;
        while ((count = stream.Read(buffer)) > 0)
        {
            if (bytes.Length + count > OsuBeatmapReader.MaximumFileBytes) throw new InvalidDataException(L.Get("core.reader.fileLimit"));
            bytes.Write(buffer, 0, count);
        }
        string hash = Convert.ToHexString(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length))));
        bytes.Position = 0;
        using var reader = new StreamReader(bytes, Encoding.UTF8, true);
        string text = reader.ReadToEnd();
        if (WorkspaceProject.Hash(path) != hash) throw new IOException(L.Get("library.exportConflict", path));
        return new(System.IO.Path.GetFullPath(path), hash, text, OsuBeatmapReader.Read(text, path));
    }

    public static WorkspaceSyncScan Scan(WorkspaceSession session, string songs, bool searchMissing = true, CancellationToken cancellation = default, Guid? difficultyId = null)
    {
        var entries = session.Manifest.Difficulties.Where(e => difficultyId is null || e.Id == difficultyId).ToList();
        var activeEntries = entries.Where(e => !e.FaOnly).ToArray();
        var ignoredPaths = session.Manifest.Difficulties.Where(e => e.FaOnly).Select(Target).OfType<string>().ToHashSet(Paths);
        var files = new Dictionary<string, WorkspaceSyncCandidate>(Paths);
        var errors = new List<string>();
        var roots = new HashSet<string>(Paths);
        var trackedPaths = activeEntries.Select(Target).OfType<string>().ToHashSet(Paths);
        var associatedFolders = trackedPaths.Select(p => System.IO.Path.GetDirectoryName(p)!).ToHashSet(Paths);
        var signatures = new HashSet<string>();
        var firstObjects = new HashSet<string>();
        foreach (var entry in activeEntries.Where(e => e.Sync is not null))
        {
            var objects = ObjectLines(entry.Sync!.Text);
            if (objects.Length == 0) continue;
            signatures.Add(Digest(string.Join("\n", objects)));
            firstObjects.Add(objects[0]);
        }
        var onlineIds = activeEntries.Where(e => e.Sync is not null).Select(e => OnlineIdentity(e.Sync!.Text)).OfType<string>().ToHashSet();
        bool missingAssociation = activeEntries.Any(NeedsReferenceSearch);
        if (!string.IsNullOrWhiteSpace(songs) && missingAssociation && searchMissing) roots.Add(System.IO.Path.GetFullPath(songs));
        foreach (var path in activeEntries.Select(Target).OfType<string>())
            if (string.IsNullOrWhiteSpace(songs) || !missingAssociation || !searchMissing || !WorkspaceProject.Within(songs, path)) roots.Add(System.IO.Path.GetDirectoryName(path)!);
        if (difficultyId is not null && !missingAssociation)
        {
            foreach (string path in trackedPaths)
            {
                cancellation.ThrowIfCancellationRequested();
                try { files[path] = ReadStable(path); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { errors.Add(path); }
            }
            roots.Clear();
        }
        foreach (var root in roots)
        {
            try
            {
                if (!Directory.Exists(root)) { errors.Add(root); continue; }
                foreach (string file in Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint })
                    .Where(p => System.IO.Path.GetExtension(p).Equals(".osu", StringComparison.OrdinalIgnoreCase)))
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (ignoredPaths.Contains(file)) continue;
                    try
                    {
                        if (new FileInfo(file).Length > OsuBeatmapReader.MaximumFileBytes)
                        {
                            if (trackedPaths.Contains(file)) errors.Add(file);
                            continue;
                        }
                        if (LibraryDatabase.ReadMetadata(file) is not null)
                        {
                            // A missing association may require searching a very large Songs root. Retain full
                            // documents only for this set or identity candidates, not for the entire library.
                            if (!associatedFolders.Contains(System.IO.Path.GetDirectoryName(file)!))
                            {
                                if (!DiscoveryHeadMatches(file, firstObjects, onlineIds, cancellation)) continue;
                                string text = File.ReadAllText(file);
                                if (!signatures.Contains(ObjectSignature(text)) && (OnlineIdentity(text) is not { } identity || !onlineIds.Contains(identity))) continue;
                            }
                            files[file] = ReadStable(file);
                        }
                        else if (trackedPaths.Contains(file)) errors.Add(file);
                    }
                    catch (InvalidDataException) { if (trackedPaths.Contains(file)) errors.Add(file); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { errors.Add(file); }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { errors.Add(root); }
        }
        var results = new List<WorkspaceSyncStatus>();
        Dictionary<string, List<WorkspaceSyncCandidate>>? byObjects = null;
        var duplicates = WorkspaceAssociations.Claims(System.IO.Path.GetDirectoryName(session.Directory)!)
            .Where(c => !Paths.Equals(c.Project, session.Directory)).ToArray();
        // A missing copy must not steal a surviving difficulty's exact association,
        // even when their objects or copied online IDs are identical.
        var occupied = trackedPaths.Concat(ignoredPaths).Concat(duplicates.Select(c => c.Target)).Where(File.Exists).ToHashSet(Paths);
        foreach (var entry in entries)
        {
            cancellation.ThrowIfCancellationRequested();
            string? path = Target(entry);
            if (entry.FaOnly || path is null) { results.Add(new(entry.Id, WorkspaceSyncState.Local, null, [])); continue; }
            files.TryGetValue(path, out var exact);
            if (exact is null && File.Exists(path))
            {
                results.Add(new(entry.Id, WorkspaceSyncState.Unavailable, null, [], path)); continue;
            }
            var candidates = new List<WorkspaceSyncCandidate>();
            if (exact is null && entry.Sync is { } baseline)
            {
                // Empty object lists contain no identity evidence for recovering a missing path.
                if (ObjectLines(baseline.Text).Length > 0)
                {
                    string objects = ObjectSignature(baseline.Text);
                    byObjects ??= files.Values.GroupBy(f => ObjectSignature(f.Text)).ToDictionary(g => g.Key, g => g.ToList());
                    if (byObjects.TryGetValue(objects, out var matches)) candidates.AddRange(matches.Where(f => !occupied.Contains(f.Path)));
                }
                if (candidates.Count == 0)
                {
                    var original = OsuBeatmapReader.Read(baseline.Text, baseline.Path);
                    string? id = OsuBeatmapReader.Setting(original, "Metadata", "BeatmapID"), set = OsuBeatmapReader.Setting(original, "Metadata", "BeatmapSetID");
                    if (long.TryParse(id, out long beatmapId) && beatmapId > 0 && long.TryParse(set, out long setId) && setId > 0)
                        candidates.AddRange(files.Values.Where(f => !occupied.Contains(f.Path) && OsuBeatmapReader.Setting(f.Document, "Metadata", "BeatmapID") == id
                            && OsuBeatmapReader.Setting(f.Document, "Metadata", "BeatmapSetID") == set));
                }
            }
            if (exact is not null)
            {
                // A known live path remains the primary association; alternate copies never steal it.
                candidates.Clear(); candidates.Add(exact);
            }
            if (candidates.Count == 0)
            {
                results.Add(new(entry.Id, errors.Count > 0 ? WorkspaceSyncState.Unavailable : WorkspaceSyncState.Missing, null, [], string.Join("\n", errors)));
                continue;
            }
            if (candidates.Count > 1)
            {
                results.Add(new(entry.Id, WorkspaceSyncState.Ambiguous, null, candidates.Select(c => c.Path).ToArray())); continue;
            }
            var candidate = candidates[0];
            bool duplicate = session.Manifest.Difficulties.Any(e => e.Id != entry.Id && Paths.Equals(Target(e), candidate.Path))
                || duplicates.Any(c => Paths.Equals(c.Target, candidate.Path) || Paths.Equals(c.Target, path)
                || Paths.Equals(System.IO.Path.GetDirectoryName(c.Target), System.IO.Path.GetDirectoryName(candidate.Path)));
            var state = duplicate ? WorkspaceSyncState.Duplicate : entry.Sync is null
                ? WorkspaceSyncState.NeedsBaseline
                : !Paths.Equals(path, candidate.Path) || candidate.Hash != (entry.ExportHash ?? entry.SourceHash)
                    || AudioHash(candidate.Document.AudioPath) != entry.Sync.AudioHash ? WorkspaceSyncState.Changed : WorkspaceSyncState.Current;
            if (!duplicate && candidate.Document.AudioPath is { } audio && !File.Exists(audio)
                && (session.Project.Difficulties.FirstOrDefault(d => d.Id == entry.Id)?.Document.AudioPath is not { } localAudio || !File.Exists(localAudio)))
                state = WorkspaceSyncState.AudioMissing;
            results.Add(new(entry.Id, state, candidate, []));
        }
        foreach (var group in results.Where(r => r.Candidate is not null).GroupBy(r => r.Candidate!.Path, Paths).Where(g => g.Count() > 1).ToArray())
        {
            bool exactClaims = group.All(item => Paths.Equals(Target(entries.Single(e => e.Id == item.DifficultyId)), group.Key));
            foreach (var item in group.ToArray()) results[results.IndexOf(item)] = exactClaims
                ? item with { State = WorkspaceSyncState.Duplicate }
                : item with { State = WorkspaceSyncState.Ambiguous, Candidate = null, Candidates = [group.Key] };
        }
        var known = results.SelectMany(r => r.Candidate is { } c ? new[] { c.Path } : r.Candidates).Concat(ignoredPaths).ToHashSet(Paths);
        var folders = activeEntries.Select(Target).OfType<string>().Select(p => System.IO.Path.GetDirectoryName(p)!)
            .Concat(results.Where(r => r.Candidate is not null).Select(r => System.IO.Path.GetDirectoryName(r.Candidate!.Path)!)).ToHashSet(Paths);
        return new(results, difficultyId is not null ? [] : files.Values.Where(f => folders.Contains(System.IO.Path.GetDirectoryName(f.Path)!) && !known.Contains(f.Path)).ToArray());
    }

    private static bool DiscoveryHeadMatches(string path, HashSet<string> firstObjects, HashSet<string> onlineIds, CancellationToken cancellation)
    {
        using var reader = new StreamReader(path);
        bool metadata = false, objects = false, foundObject = false;
        string? id = null, set = null;
        while (reader.ReadLine() is { } raw)
        {
            cancellation.ThrowIfCancellationRequested();
            string line = raw.Trim();
            if (line.StartsWith('[')) { metadata = line == "[Metadata]"; objects = line == "[HitObjects]"; continue; }
            if (metadata)
            {
                int colon = line.IndexOf(':');
                if (colon >= 0)
                {
                    string key = line[..colon].Trim();
                    if (key == "BeatmapID") id = line[(colon + 1)..].Trim();
                    if (key == "BeatmapSetID") set = line[(colon + 1)..].Trim();
                }
            }
            if (!objects || foundObject || !OsuBeatmapReader.IsDataLine(line)) continue;
            foundObject = true;
            // A different normalized head cannot have the same complete object signature.
            if (firstObjects.Contains(ObjectLines("[HitObjects]\n" + line)[0])) return true;
            if (onlineIds.Count == 0) return false;
        }
        return long.TryParse(id, out long mapId) && mapId > 0 && long.TryParse(set, out long setId) && setId > 0
                && onlineIds.Contains(setId + "/" + mapId);
    }

    public static WorkspaceMerge CompareWithoutBaseline(MapDocument local, WorkspaceSyncCandidate external, string directory, bool compensate)
    {
        var output = OsuBeatmapWriter.Serialize(local, compensate);
        // This snapshot aligns the two current versions; it is not evidence of a shared ancestor.
        var comparison = new WorkspaceDifficulty { Sync = new WorkspaceSyncBaseline
        {
            Path = local.SourcePath ?? external.Path, Text = output.Text,
            Authoring = ProjectSerializer.Serialize(local, SnapshotPath(directory)),
            ObjectSources = output.ObjectSources.ToList(), AudioHash = AudioHash(local.AudioPath), RetainedObjectsRecorded = true
        } };
        var merge = Merge(comparison, local, external, directory, compensate, allowAutomaticObjects: false);
        var ours = Fields(output.ReadBack); var theirs = Fields(external.Document);
        var objects = merge.Conflicts.Where(c => c.Key.StartsWith("$objects:")).ToArray();
        merge.Conflicts.Clear();
        foreach (string key in ours.Keys.Union(theirs.Keys))
        {
            merge.Fields[key] = key == "TimingPoints/" ? WorkspaceTimingSynchronization.Text(WorkspaceTimingSynchronization.Normalize(local.TimingPoints)) : ours.GetValueOrDefault(key);
            if (key == "Editor/TimelineZoom") { merge.Fields[key] = theirs.GetValueOrDefault(key); continue; }
            if (!FieldEquals(key, ours.GetValueOrDefault(key), theirs.GetValueOrDefault(key), output.ReadBack, external.Document))
            {
                if (key == "TimingPoints/")
                {
                    merge.ExternalTiming = WorkspaceTimingSynchronization.Text(WorkspaceTimingSynchronization.ProjectChanges(
                        local.TimingPoints, output.ReadBack.TimingPoints, external.Document.TimingPoints));
                    if (WorkspaceTimingSynchronization.Conflict(output.ReadBack.TimingPoints, external.Document.TimingPoints) is { } timing)
                        merge.Conflicts.Add(timing);
                }
                else merge.Conflicts.Add(new(key, ours.GetValueOrDefault(key) ?? "", theirs.GetValueOrDefault(key) ?? ""));
            }
        }
        if (AudioHash(local.AudioPath) != AudioHash(external.Document.AudioPath))
            merge.Conflicts.Add(new("$audio", local.AudioPath ?? "", external.Document.AudioPath ?? ""));
        merge.Conflicts.AddRange(objects);
        WorkspaceEventReview.Prepare(merge);
        return merge;
    }

    public static WorkspaceMerge Merge(WorkspaceDifficulty entry, MapDocument local, WorkspaceSyncCandidate external, string directory, bool compensate, bool allowAutomaticObjects = true)
    {
        if (entry.Sync is not { } baseline) throw new InvalidOperationException(L.Get("sync.baseline"));
        baseline.RetainedObjects = baseline.RetainedObjects.Select(r =>
            new WorkspaceRetainedObjects(r.Sources, r.ExternalLines.Select(NormalizeObject).ToList())).ToList();
        var original = ProjectSerializer.Read(baseline.Authoring, SnapshotPath(directory));
        if (!baseline.RetainedObjectsRecorded)
        {
            // Older baselines already record the accepted pair of versions, even though
            // they did not store the unresolved export differences as explicit groups.
            var historical = new WorkspaceSyncCandidate(baseline.Path, Digest(baseline.Text), baseline.Text, OsuBeatmapReader.Read(baseline.Text, baseline.Path));
            var comparison = CompareWithoutBaseline(original, historical, directory, compensate);
            baseline.RetainedObjects = comparison.Objects.Select(g => new WorkspaceRetainedObjects(g.Sources.ToList(), g.Lines.ToList())).ToList();
            baseline.RetainedObjectsRecorded = true;
        }
        var merge = new WorkspaceMerge { Local = local.DeepClone(), External = external, Baseline = original, PreviouslyRetained = baseline.RetainedObjects, Compensate = compensate };
        if (external.Text == baseline.Text && AudioHash(external.Document.AudioPath) == baseline.AudioHash
            && AuthoringChanged(local, original))
        {
            merge.CanExportLocalChanges = entry.ExportConfirmed;
            return merge;
        }
        var emittedBaseline = OsuBeatmapReader.Read(baseline.Text, baseline.Path);
        var baseFields = Fields(emittedBaseline);
        var authorFields = Fields(original); var localFields = Fields(local); var externalFields = Fields(external.Document);
        foreach (string key in baseFields.Keys.Concat(authorFields.Keys).Concat(localFields.Keys).Concat(externalFields.Keys).Distinct())
        {
            baseFields.TryGetValue(key, out var before); authorFields.TryGetValue(key, out var authorBefore);
            localFields.TryGetValue(key, out var ours); externalFields.TryGetValue(key, out var theirs);
            if (key == "Editor/TimelineZoom") { merge.Fields[key] = theirs; continue; }
            bool outsideChanged = !FieldEquals(key, before, theirs, emittedBaseline, external.Document),
                insideChanged = !FieldEquals(key, authorBefore, ours, original, local) || baseline.LocalOverrides.Contains(key);
            merge.Fields[key] = outsideChanged && !insideChanged ? theirs : ours;
            if (key == "TimingPoints/")
            {
                merge.Fields[key] = ours;
                if (outsideChanged || insideChanged)
                {
                    if (outsideChanged && baseline.LocalOverrides.Contains(key))
                    {
                        // Replay only edits since the accepted external snapshot. Earlier
                        // local choices must survive unrelated external timing changes.
                        var incoming = WorkspaceTimingSynchronization.ProjectChanges(original.TimingPoints,
                            emittedBaseline.TimingPoints, external.Document.TimingPoints);
                        merge.ExternalTiming = WorkspaceTimingSynchronization.Text(incoming);
                        if (WorkspaceTimingSynchronization.Conflict(local.TimingPoints, incoming) is { } changedTiming)
                            merge.Conflicts.Add(changedTiming);
                        continue;
                    }
                    var timingBaseline = baseline.LocalOverrides.Contains(key) ? OsuBeatmapWriter.Serialize(original, compensate).ReadBack.TimingPoints
                        : emittedBaseline.TimingPoints;
                    // Generated SV belongs to the emitted baseline. Transfer only actual
                    // external timing edits back to authoring, preserving unrelated points.
                    merge.ExternalTiming = WorkspaceTimingSynchronization.Text(WorkspaceTimingSynchronization.ProjectChanges(
                        original.TimingPoints, timingBaseline, external.Document.TimingPoints));
                    var localTiming = WorkspaceTimingSynchronization.ProjectChanges(timingBaseline, original.TimingPoints, local.TimingPoints);
                    if (WorkspaceTimingSynchronization.Conflict(localTiming, external.Document.TimingPoints) is { } timing)
                    {
                        merge.Conflicts.Add(timing);
                        if (!outsideChanged && FieldEquals(key, ours, authorBefore) && baseline.LocalOverrides.Contains(key)) merge.PreviouslyResolved.Add(key);
                    }
                }
                continue;
            }
            if ((IsMetadataField(key) || outsideChanged || insideChanged) && !FieldEquals(key, ours, theirs, local, external.Document))
            {
                merge.Fields[key] = ours;
                merge.Conflicts.Add(new(key, ours ?? "", theirs ?? ""));
                if (!outsideChanged && FieldEquals(key, ours, authorBefore, local, original) && baseline.LocalOverrides.Contains(key)) merge.PreviouslyResolved.Add(key);
            }
        }
        string? localAudio = AudioHash(local.AudioPath), externalAudio = AudioHash(external.Document.AudioPath);
        if (localAudio is null && Paths.Equals(local.AudioPath, original.AudioPath)) localAudio = baseline.AudioHash;
        if (localAudio != baseline.AudioHash && externalAudio != baseline.AudioHash && localAudio != externalAudio)
            merge.Conflicts.Add(new("$audio", local.AudioPath ?? "", external.Document.AudioPath ?? ""));

        string[] beforeLines = ObjectLines(baseline.Text), afterLines = ObjectLines(external.Text);
        var retainedSources = baseline.RetainedObjects.SelectMany(r => r.ExternalLines.Select(line => (Line: line, r.Sources)))
            .GroupBy(p => p.Line).ToDictionary(g => g.Key, g => g.SelectMany(p => p.Sources).Distinct().ToArray());
        Guid[] SourcesAt(int index)
        {
            return retainedSources.TryGetValue(beforeLines[index], out var retained) ? retained
                : [index < baseline.ObjectSources.Count ? baseline.ObjectSources[index] : Guid.Empty];
        }
        var (beforeKeys, afterKeys) = AnchorKeys(beforeLines, afterLines);
        var rawTimes = emittedBaseline.Fruits.Select(f => (f.SourceOrder, f.TimeMs))
            .Concat(emittedBaseline.ImportedSliders.Select(f => (f.SourceOrder, f.TimeMs)))
            .Concat(emittedBaseline.BananaShowers.Select(f => (f.SourceOrder, f.TimeMs)))
            .ToDictionary(p => p.SourceOrder, p => p.TimeMs);
        var beforePlayable = new WorkspacePlayableComparison(emittedBaseline);
        var afterPlayable = new WorkspacePlayableComparison(external.Document);
        var beforeHeads = beforeLines.Select((line, i) => (Key: ObjectKey(line), Index: i))
            .GroupBy(p => p.Key).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Index);
        var afterHeads = afterLines.Select((line, i) => (Key: ObjectKey(line), Index: i))
            .GroupBy(p => p.Key).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Index);
        foreach (var head in beforeHeads)
        {
            if (!head.Key.EndsWith("/2") || !afterHeads.TryGetValue(head.Key, out int j)) continue;
            int i = head.Value;
            if (SliderAttributes(beforeLines[i]) == SliderAttributes(afterLines[j]) && beforePlayable.Equivalent(i, afterPlayable, j))
                beforeKeys[i] = afterKeys[j] = "$playable:" + head.Key;
            else { beforeKeys[i] += "$before"; afterKeys[j] += "$after"; }
        }
        if (!beforeKeys.SequenceEqual(afterKeys))
        {
            // Unique save-equivalent lines anchor ordered runs. Unmatched runs are explicit groups, never guessed identities.
            var counts = beforeKeys.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var positions = afterKeys.Select((line, index) => (line, index)).GroupBy(x => x.line)
                .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().index);
            var anchors = new List<(int Before, int After)> { (-1, -1) };
            for (int i = 0; i < beforeLines.Length; i++)
                if (counts[beforeKeys[i]] == 1 && positions.TryGetValue(beforeKeys[i], out int j) && j > anchors[^1].After) anchors.Add((i, j));
            anchors.Add((beforeLines.Length, afterLines.Length));
            foreach (var anchor in anchors.Where(a => a.Before >= 0 && a.Before < baseline.ObjectSources.Count))
            {
                Guid id = baseline.ObjectSources[anchor.Before];
                if (id != Guid.Empty) merge.ExternalOrders[id] = Math.Min(merge.ExternalOrders.GetValueOrDefault(id, int.MaxValue), anchor.After);
            }
            var changed = new List<(HashSet<Guid> Sources, List<string> Lines, HashSet<string> Before)>();
            for (int k = 1; k < anchors.Count; k++)
            {
                var a = anchors[k - 1]; var b = anchors[k];
                if (a.Before + 1 == b.Before && a.After + 1 == b.After) continue;
                int beforeCount = b.Before - a.Before - 1, afterCount = b.After - a.After - 1;
                if (beforeCount == afterCount && beforeCount > 1
                    && Enumerable.Range(1, beforeCount).All(offset => (ObjectKey(beforeLines[a.Before + offset]) == ObjectKey(afterLines[a.After + offset])
                        || SoundEditOnly(beforeLines[a.Before + offset], afterLines[a.After + offset], rawTimes.GetValueOrDefault(a.Before + offset)))))
                {
                    for (int offset = 1; offset <= beforeCount; offset++)
                    {
                        var sources = SourcesAt(a.Before + offset);
                        if (sources.Contains(Guid.Empty)) break;
                        changed.Add((sources.ToHashSet(), [afterLines[a.After + offset]], [beforeLines[a.Before + offset]]));
                    }
                    if (Enumerable.Range(a.Before + 1, beforeCount).All(i => !SourcesAt(i).Contains(Guid.Empty))) continue;
                }
                var ids = Enumerable.Range(a.Before + 1, b.Before - a.Before - 1)
                    .SelectMany(SourcesAt).ToHashSet();
                if (ids.Contains(Guid.Empty)) { ids = SourceIds(original).Select(p => p.Id).ToHashSet(); changed.Clear(); changed.Add((ids, afterLines.ToList(), beforeLines.ToHashSet())); break; }
                var lines = afterLines.Skip(a.After + 1).Take(b.After - a.After - 1).ToList();
                changed.Add((ids, lines, beforeLines.Skip(a.Before + 1).Take(beforeCount).ToHashSet()));
            }
            // A moved object can cross an unchanged anchor. Keep the unmatched removal and
            // insertion together rather than presenting an invented absence on each side.
            var removals = changed.Where(c => c.Sources.Count > 0 && c.Lines.Count == 0).ToArray();
            var insertions = changed.Where(c => c.Sources.Count == 0 && c.Before.Count == 0 && c.Lines.Count > 0).ToArray();
            if (removals.Length > 0 && insertions.Length > 0)
            {
                var related = removals.Concat(insertions).ToArray();
                int index = related.Min(c => changed.IndexOf(c));
                var joined = (related.SelectMany(c => c.Sources).ToHashSet(), related.SelectMany(c => c.Lines).ToList(), related.SelectMany(c => c.Before).ToHashSet());
                foreach (var item in related) changed.Remove(item);
                changed.Insert(index, joined);
            }
            // One authoring curve may emit many lines; accepting part would destroy the rest of that curve.
            foreach (var change in changed.ToArray())
            {
                if (!changed.Contains(change)) continue;
                foreach (var other in changed.ToArray())
                    if (!ReferenceEquals(change.Sources, other.Sources) && change.Sources.Overlaps(other.Sources))
                    { change.Sources.UnionWith(other.Sources); change.Lines.AddRange(other.Lines); change.Before.UnionWith(other.Before); changed.Remove(other); }
            }
            var incomingOrders = afterLines.Select((line, i) => (line, i)).GroupBy(p => p.line)
                .ToDictionary(g => g.Key, g => g.First().i);
            int n = 0;
            var localOutput = OsuBeatmapWriter.Serialize(local, compensate);
            var authoringOutput = allowAutomaticObjects ? OsuBeatmapWriter.Serialize(original, compensate) : null;
            var localObjectLines = ObjectLines(localOutput.Text);
            var authoringObjectLines = authoringOutput is null ? [] : ObjectLines(authoringOutput.Text);
            string[] OutputFor(string[] lines, OsuWriteResult output, HashSet<Guid> ids) => lines
                .Where((_, i) => ids.Contains(output.ObjectSources[i])).ToArray();
            foreach (var change in changed)
            {
                // Include unchanged output members of a changed multi-output source.
                for (int i = 0; i < beforeLines.Length; i++)
                    if (SourcesAt(i).Any(change.Sources.Contains) && anchors.Any(a => a.Before == i)) { change.Lines.Add(afterLines[anchors.First(a => a.Before == i).After]); change.Before.Add(beforeLines[i]); }
                change.Lines.Sort((a, b) => incomingOrders[a].CompareTo(incomingOrders[b]));
                string key = "$objects:" + n++;
                merge.Objects.Add((key, change.Sources.ToArray(), change.Lines.ToArray()));
                merge.ChangedBeforeLines[key] = change.Before.ToArray();
                var ours = OutputFor(localObjectLines, localOutput, change.Sources);
                var before = beforeLines.Select((line, i) => (Line: line, Order: i)).Where(p => change.Before.Contains(p.Line)).ToArray();
                bool soundOnly = before.Length == change.Lines.Count && before.Zip(change.Lines).All(p =>
                    SoundEditOnly(p.First.Line, p.Second, rawTimes.GetValueOrDefault(p.First.Order))
                    && (!ObjectKey(p.First.Line).EndsWith("/2")
                        || beforePlayable.Equivalent(p.First.Order, afterPlayable, incomingOrders[p.Second])));
                // A shared authoring baseline is required before accepting an external-only sound edit.
                bool automatic = authoringOutput is not null && soundOnly
                    && (ours.SequenceEqual(OutputFor(authoringObjectLines, authoringOutput, change.Sources)) || ours.SequenceEqual(change.Lines))
                    && !change.Before.Any(line => retainedSources.ContainsKey(line));
                if (local.Tracks.Any(t => change.Sources.Contains(t.Id) && t.StreamSnapDivisor is not null))
                {
                    if (TryPreserveStreamSounds(local, localOutput, change.Sources, change.Lines, compensate, out var sounds))
                        merge.PreservedStreamSounds[key] = sounds;
                    else { automatic = false; merge.AuthoringReviewObjects.Add(key); }
                    if (merge.Conflicts.Any(c => c.Key == "TimingPoints/"))
                    { automatic = false; merge.AuthoringReviewObjects.Add(key); }
                }
                if (automatic)
                    merge.AutomaticObjects.Add(key);
                else
                    merge.Conflicts.Add(new(key, string.Join("\n", ours), string.Join("\n", change.Lines)));
            }
        }
        if (baseline.RetainedObjects.Count > 0)
        {
            var output = OsuBeatmapWriter.Serialize(local, compensate);
            var localLines = ObjectLines(output.Text);
            foreach (var retained in baseline.RetainedObjects)
            {
                if (merge.Objects.Any(g => g.Sources.Intersect(retained.Sources).Any()
                    || merge.ChangedBeforeLines[g.Key].Intersect(retained.ExternalLines).Any())) continue;
                var ours = localLines.Where((_, i) => retained.Sources.Contains(output.ObjectSources[i])).ToArray();
                if (ours.SequenceEqual(retained.ExternalLines)) continue;
                string key = "$objects:resolved:" + merge.PreviouslyResolved.Count;
                merge.Objects.Add((key, retained.Sources.ToArray(), retained.ExternalLines.ToArray()));
                merge.ChangedBeforeLines[key] = retained.ExternalLines.ToArray();
                var sources = retained.Sources.ToHashSet();
                if (local.Tracks.Any(t => sources.Contains(t.Id) && t.StreamSnapDivisor is not null))
                {
                    if (TryPreserveStreamSounds(local, output, sources, retained.ExternalLines, compensate, out var sounds))
                        merge.PreservedStreamSounds[key] = sounds;
                    else merge.AuthoringReviewObjects.Add(key);
                    if (merge.Conflicts.Any(c => c.Key == "TimingPoints/")) merge.AuthoringReviewObjects.Add(key);
                }
                merge.PreviouslyResolved.Add(key);
                merge.Conflicts.Add(new(key, string.Join('\n', ours), string.Join('\n', retained.ExternalLines)));
            }
        }
        WorkspaceEventReview.Prepare(merge, baseFields.GetValueOrDefault("Events/"));
        var ordered = merge.Conflicts.OrderBy(c => merge.PreviouslyResolved.Contains(c.Key)).ToArray();
        merge.Conflicts.Clear(); merge.Conflicts.AddRange(ordered);
        return merge;
    }

    private static bool TryPreserveStreamSounds(MapDocument local, OsuWriteResult output, HashSet<Guid> sources,
        IReadOnlyList<string> incoming, bool compensate, out EventHitsound[] sounds)
    {
        sounds = [];
        if (sources.Any(id => !local.Tracks.Any(t => t.Id == id && t.StreamSnapDivisor is not null))) return false;
        var events = CatchStreamConverter.Convert(local, compensate).Objects.Where(o => sources.Contains(o.SourceId))
            .GroupBy(o => o.SourceId).ToDictionary(g => g.Key, g => new Queue<ConvertedCatchObject>(g.OrderBy(o => o.TimeMs).ThenBy(o => o.EventIndex)));
        var orders = output.ObjectSources.Where(sources.Contains).ToArray();
        if (orders.Length != incoming.Count) return false;
        var transferred = new List<EventHitsound>();
        for (int i = 0; i < incoming.Count; i++)
        {
            if (!events.TryGetValue(orders[i], out var queue) || queue.Count == 0) return false;
            var target = queue.Dequeue();
            var parsed = new MapDocument(); OsuBeatmapReader.ParseObject(parsed, incoming[i], 0);
            if (parsed.Fruits.Count != 1) return false;
            var playable = CatchStreamConverter.Convert(parsed, compensate).Objects;
            if (playable.Count != 1) return false;
            var sample = new HitsoundResolver(parsed, playable).EventSettings(playable[0]);
            transferred.Add(sample with { SourceId = target.SourceId, EventIndex = target.EventIndex });
        }
        var candidate = local.DeepClone();
        candidate.HitsoundOverrides.RemoveAll(s => sources.Contains(s.SourceId));
        candidate.HitsoundOverrides.AddRange(transferred);
        OsuWriteResult verified;
        try { verified = OsuBeatmapWriter.Serialize(candidate, compensate); }
        catch (InvalidDataException) { return false; }
        if (!ObjectLines(verified.Text).Where((_, i) => sources.Contains(verified.ObjectSources[i])).SequenceEqual(incoming)) return false;
        sounds = transferred.ToArray();
        return true;
    }

    public static MapDocument Resolve(WorkspaceMerge merge, IReadOnlyDictionary<string, bool> externalChoices)
    {
        if (merge.NativeDifficulty) return ResolveNativeDifficulty(merge, externalChoices);
        if (merge.AutomaticObjects.Count > 0)
        {
            var choices = externalChoices.ToDictionary();
            foreach (string key in merge.AutomaticObjects) choices[key] = true;
            externalChoices = choices;
        }
        if (merge.CanExportLocalChanges) return merge.Local.DeepClone();
        foreach (var conflict in merge.Conflicts)
            if (!externalChoices.ContainsKey(conflict.Key) && !merge.PreviouslyResolved.Contains(conflict.Key)) throw new InvalidOperationException(L.Get("sync.unresolved"));
        var result = merge.Local.DeepClone();
        WorkspaceTimingSynchronization.NormalizeDocument(result);
        var fields = new Dictionary<string, string?>(merge.Fields);
        var outside = Fields(merge.External.Document);
        foreach (var conflict in merge.Conflicts.Where(c => !c.Key.StartsWith('$') && !(merge.EventReview is not null && c.Key.StartsWith("Events/"))))
            if (externalChoices.GetValueOrDefault(conflict.Key)) fields[conflict.Key] = conflict.Key == "TimingPoints/"
                ? merge.ExternalTiming ?? outside.GetValueOrDefault(conflict.Key) : outside.GetValueOrDefault(conflict.Key);
        if (merge.EventReview is { } events) fields["Events/"] = events.Resolve(externalChoices);
        ApplyFields(result, fields, merge.External.Path);
        WorkspaceTimingSynchronization.AdoptEquivalentRedPrecision(result, merge.External.Document);
        foreach (var group in merge.Objects)
        {
            if (!externalChoices.GetValueOrDefault(group.Key)) continue;
            var ids = group.Sources.ToHashSet();
            if (merge.PreservedStreamSounds.ContainsKey(group.Key)
                && TryPreserveStreamSounds(result, OsuBeatmapWriter.Serialize(result, merge.Compensate), ids, group.Lines,
                    merge.Compensate, out var sounds))
            {
                result.HitsoundOverrides.RemoveAll(s => ids.Contains(s.SourceId));
                result.HitsoundOverrides.AddRange(sounds);
                continue;
            }
            result.Fruits.RemoveAll(f => ids.Contains(f.Id)); result.Tracks.RemoveAll(f => ids.Contains(f.Id));
            result.ImportedSliders.RemoveAll(f => ids.Contains(f.Id)); result.BananaShowers.RemoveAll(f => ids.Contains(f.Id));
            var positions = ObjectLines(merge.External.Text).Select((line, i) => (line, i)).GroupBy(p => p.line)
                .ToDictionary(g => g.Key, g => new Queue<int>(g.Select(p => p.i)));
            foreach (string line in group.Lines) OsuBeatmapReader.ParseObject(result, line, positions[line].Dequeue());
        }
        var incomingSliders = merge.External.Document.ImportedSliders.GroupBy(s => SliderShape(s.OriginalLine ?? ""))
            .Where(g => g.Key is not null).ToDictionary(g => g.Key!, g => g.First());
        foreach (var slider in result.ImportedSliders)
        {
            if (SliderShape(slider.OriginalLine ?? "") is not { } shape || !incomingSliders.TryGetValue(shape, out var incoming)) continue;
            double incomingSv = ImportedSliderConverter.SliderVelocityAt(merge.External.Document, incoming)
                * merge.External.Document.EffectiveSliderMultiplier / result.SliderMultiplier;
            if (slider.SliderVelocityMultiplier is null)
            {
                slider.SliderVelocityMultiplier = incomingSv; slider.ProcessedSliderVelocityMultiplier = null;
                slider.RandomizationSource = null; slider.RandomizationTrack = null; slider.RandomizationBaseVelocity = null;
            }
        }
        if (merge.Objects.Any(g => externalChoices.GetValueOrDefault(g.Key)))
        {
            PreserveCurves(merge, result, merge.Objects.Where(g => externalChoices.GetValueOrDefault(g.Key)).SelectMany(g => g.Sources).ToHashSet());
            foreach (var f in result.Fruits) if (merge.ExternalOrders.TryGetValue(f.Id, out int order)) f.SourceOrder = order;
            foreach (var f in result.Tracks) if (merge.ExternalOrders.TryGetValue(f.Id, out int order)) f.SourceOrder = order;
            foreach (var f in result.ImportedSliders) if (merge.ExternalOrders.TryGetValue(f.Id, out int order)) f.SourceOrder = order;
            foreach (var f in result.BananaShowers) if (merge.ExternalOrders.TryGetValue(f.Id, out int order)) f.SourceOrder = order;
        }
        if (externalChoices.TryGetValue("$audio", out bool audio)) result.AudioPath = audio ? merge.External.Document.AudioPath : merge.Local.AudioPath;
        else if (merge.Fields.GetValueOrDefault("General/AudioFilename") == OsuBeatmapReader.Setting(merge.Local, "General", "AudioFilename")
            && merge.Local.AudioPath is not null && !Paths.Equals(merge.Local.AudioPath, merge.Baseline.AudioPath)) result.AudioPath = merge.Local.AudioPath;
        result.SourcePath = merge.External.Path;
        OsuBeatmapReader.Validate(result);
        return result;
    }

    public static MapDocument ResolveExternal(WorkspaceMerge merge)
    {
        if (merge.NativeDifficulty) return merge.External.Document.DeepClone();
        var result = merge.External.Document.DeepClone();
        PreserveCurves(merge, result, merge.Local.Tracks.Select(t => t.Id).ToHashSet());
        PreserveStreams(merge, result);
        WorkspaceTimingSynchronization.NormalizeDocument(result);
        OsuBeatmapReader.Validate(result);
        return result;
    }

    private static void PreserveCurves(WorkspaceMerge merge, MapDocument target, HashSet<Guid> eligible)
    {
        if (!merge.Local.Tracks.Any(t => eligible.Contains(t.Id))) return;
        var output = OsuBeatmapWriter.Serialize(merge.Local, merge.Compensate);
        var lines = ObjectLines(output.Text);
        var emitted = lines.Select((line, i) => (Line: line, Id: output.ObjectSources[i]))
            .GroupBy(p => p.Id).Where(g => g.Count() == 1).Select(g => g.Single())
            .GroupBy(p => SliderShape(p.Line)).Where(g => g.Key is not null && g.Count() == 1)
            .ToDictionary(g => g.Key!, g => g.Single().Id);
        var incoming = target.ImportedSliders.GroupBy(s => SliderShape(s.OriginalLine ?? ""))
            .Where(g => g.Key is not null && g.Count() == 1).ToArray();
        var localTiming = new TimingMap.Lookup(output.ReadBack);
        var externalTiming = new TimingMap.Lookup(merge.External.Document);
        foreach (var group in incoming)
        {
            if (!emitted.TryGetValue(group.Key!, out var id) || !eligible.Contains(id)) continue;
            var track = merge.Local.Tracks.FirstOrDefault(t => t.Id == id);
            if (track is null) continue;
            var slider = group.Single();
            var before = localTiming.At(slider.TimeMs); var after = externalTiming.At(slider.TimeMs);
            if (before.BeatLengthMs.ToString("G15", CultureInfo.InvariantCulture) != after.BeatLengthMs.ToString("G15", CultureInfo.InvariantCulture)
                || before.SliderVelocityMultiplier.ToString("G15", CultureInfo.InvariantCulture) != after.SliderVelocityMultiplier.ToString("G15", CultureInfo.InvariantCulture)
                || output.ReadBack.SliderMultiplier != merge.External.Document.SliderMultiplier) continue;
            // Attributes live in the preserved line; exact exported geometry and duration
            // identify the curve without fitting new anchors or guessing duplicate objects.
            var retained = track.DeepClone();
            retained.OriginalLine = slider.OriginalLine; retained.SourceOrder = slider.SourceOrder;
            target.ImportedSliders.Remove(slider); target.Tracks.Add(retained);
        }
    }

    private static void PreserveStreams(WorkspaceMerge merge, MapDocument target)
    {
        var streams = merge.Local.Tracks.Where(t => t.StreamSnapDivisor is not null).ToArray();
        if (streams.Length == 0) return;
        var output = OsuBeatmapWriter.Serialize(merge.Local, merge.Compensate);
        var lines = ObjectLines(output.Text);
        var localCounts = lines.GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
        var externalLines = ObjectLines(merge.External.Text);
        var incoming = target.Fruits.Where(f => f.SourceOrder >= 0 && f.SourceOrder < externalLines.Length)
            .GroupBy(f => externalLines[f.SourceOrder]).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
        var groups = lines.Select((line, i) => (Line: line, Id: output.ObjectSources[i]))
            .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.Select(p => p.Line).ToArray());
        var retained = new List<(CurveTrack Track, Fruit[] Fruits, string[] Lines)>();
        var replaced = new HashSet<Guid>();
        foreach (var stream in streams)
        {
            if (!groups.TryGetValue(stream.Id, out var group) || group.Length == 0
                || group.Any(line => localCounts[line] != 1 || !incoming.ContainsKey(line))) continue;
            var fruits = group.Select(line => incoming[line]).ToArray();
            var track = stream.DeepClone();
            track.SourceOrder = fruits.Min(f => f.SourceOrder);
            replaced.UnionWith(fruits.Select(f => f.Id));
            target.Tracks.Add(track);
            retained.Add((track, fruits, group));
        }
        if (retained.Count == 0) return;
        target.Fruits.RemoveAll(f => replaced.Contains(f.Id));
        // The external timing and difficulty settings must still reproduce every
        // member of the stream; matching scattered fruits alone cannot establish that.
        Dictionary<Guid, string[]> verified = [];
        try
        {
            var candidate = OsuBeatmapWriter.Serialize(target, merge.Compensate);
            verified = ObjectLines(candidate.Text).Select((line, i) => (Line: line, Id: candidate.ObjectSources[i]))
                .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.Select(p => p.Line).ToArray());
        }
        catch (InvalidDataException) { }
        foreach (var item in retained)
            if (!verified.TryGetValue(item.Track.Id, out var group) || !group.SequenceEqual(item.Lines))
            {
                target.Tracks.Remove(item.Track);
                target.Fruits.AddRange(item.Fruits);
            }
    }

    private static string? SliderShape(string line)
    {
        var parts = NormalizeObject(line).Split(',');
        if (parts.Length < 8 || (int.Parse(parts[3], CultureInfo.InvariantCulture) & 11) != 2) return null;
        return string.Join(',', parts[0], parts[1], parts[2], parts[5], parts[6], parts[7]);
    }

    public static WorkspaceExportPlan PlanLocalChanges(WorkspaceSession session, WorkspaceDifficulty entry, WorkspaceMerge merge, OsuWriteCache? cache = null)
    {
        if (!entry.ExportConfirmed || !merge.CanExportLocalChanges || entry.Sync is not { } baseline || merge.External.Text != baseline.Text)
            throw new InvalidOperationException(L.Get("sync.baseline"));
        if (AudioHash(merge.External.Document.AudioPath) != baseline.AudioHash)
            throw new IOException(L.Get("library.exportConflict", merge.External.Path));
        return PlanResolvedChanges(session, entry, merge.Local, merge.External, merge.Compensate, cache);
    }

    public static WorkspaceExportPlan PlanResolvedChanges(WorkspaceSession session, WorkspaceDifficulty entry, MapDocument resolved,
        WorkspaceSyncCandidate external, bool compensate, OsuWriteCache? cache = null)
    {
        if (entry.FaOnly || !entry.ExportConfirmed || !Paths.Equals(Target(entry), external.Path))
            throw new InvalidOperationException(L.Get("sync.baseline"));
        WorkspaceAssociations.EnsureOwner(session, entry.Id, external.Path);
        WorkspaceProject.RejectLinks(external.Path);
        var missing = WorkspaceProject.MissingResources(BeatmapProject.FromDocuments([resolved]));
        if (missing.Count > 0) throw new IOException(L.Get("library.missingResources", string.Join("\n", missing)));
        return WorkspaceExport.WithMetadataFileName(new(entry.Id, resolved, external.Path, external.Hash,
            OsuBeatmapWriter.Serialize(resolved, compensate, cache)), external.Document);
    }

    public static void Accept(WorkspaceSession session, WorkspaceDifficulty entry, WorkspaceSyncCandidate external, MapDocument resolved, bool compensate, bool retainLocalFields = false,
        WorkspaceMerge? review = null, IReadOnlyDictionary<string, bool>? choices = null)
    {
        if (WorkspaceProject.Hash(external.Path) != external.Hash) throw new IOException(L.Get("library.exportConflict", external.Path));
        WorkspaceAssociations.EnsureOwner(session, entry.Id, external.Path);
        var output = OsuBeatmapWriter.Serialize(resolved, compensate);
        // The external baseline stays external even when the chosen local resolution has not been exported.
        var sources = ObjectLines(output.Text).SequenceEqual(ObjectLines(external.Text)) ? output.ObjectSources : MapExternalSources(resolved, external, output, entry.Sync);
        var pending = new List<string>();
        var resolvedFields = Fields(resolved); var externalFields = Fields(external.Document);
        string emittedTiming = WorkspaceTimingSynchronization.Text(WorkspaceTimingSynchronization.Normalize(output.ReadBack.TimingPoints));
        bool MatchesExternal(string key) => FieldEquals(key, key == "TimingPoints/" ? emittedTiming : resolvedFields.GetValueOrDefault(key), externalFields.GetValueOrDefault(key), resolved, external.Document);
        if (entry.Sync is { } previous && !retainLocalFields)
        {
            var oldDocument = ProjectSerializer.Read(previous.Authoring, SnapshotPath(session.Directory));
            var oldFields = Fields(oldDocument);
            pending.AddRange(resolvedFields.Keys.Union(externalFields.Keys).Where(k => (previous.LocalOverrides.Contains(k) || !FieldEquals(k, resolvedFields.GetValueOrDefault(k), oldFields.GetValueOrDefault(k), resolved, oldDocument))
                && !MatchesExternal(k)));
        }
        else pending.AddRange(resolvedFields.Keys.Union(externalFields.Keys).Where(k => !MatchesExternal(k)));
        if (review is not null && choices is not null)
            foreach (var conflict in review.Conflicts.Where(c => !c.Key.StartsWith('$')))
                if (choices.TryGetValue(conflict.Key, out bool takeExternal) && !takeExternal
                    && !MatchesExternal(conflict.Key)
                    && !pending.Contains(conflict.Key)) pending.Add(conflict.Key);
        var retained = entry.Sync?.RetainedObjects.ToList() ?? [];
        if (review is not null && choices is not null)
            foreach (var group in review.Objects)
            {
                retained.RemoveAll(r => r.Sources.Intersect(group.Sources).Any() || r.ExternalLines.Intersect(review.ChangedBeforeLines.GetValueOrDefault(group.Key) ?? []).Any());
                if (choices.TryGetValue(group.Key, out bool takeExternal) && !takeExternal)
                    retained.Add(new(group.Sources.ToList(), group.Lines.ToList()));
            }
        if (ObjectLines(output.Text).SequenceEqual(ObjectLines(external.Text))) retained.Clear();
        else
        {
            var liveSources = SourceIds(resolved).Select(p => p.Id).ToHashSet();
            retained = retained.Select(r => new WorkspaceRetainedObjects(r.Sources.Where(liveSources.Contains).ToList(), r.ExternalLines.ToList())).ToList();
        }
        entry.Sync = Capture(external.Path, resolved, session.Directory, external.Text, sources, entry.Sync);
        entry.Sync.RetainedObjects = retained;
        entry.Sync.LocalOverrides = pending;
        entry.Source = external.Path; entry.SourceHash = external.Hash;
        if (entry.ExportTarget is not null) { entry.ExportTarget = external.Path; entry.ExportHash = external.Hash; }
        if (session.Manifest.SongsRoot is { } root && WorkspaceProject.Within(root, external.Path))
            session.Manifest.SourceDirectory = System.IO.Path.GetRelativePath(root, System.IO.Path.GetDirectoryName(external.Path)!);
        else session.Manifest.ExternalSourceDirectory = System.IO.Path.GetDirectoryName(external.Path);
    }

    private static IReadOnlyList<Guid> MapExternalSources(MapDocument document, WorkspaceSyncCandidate external, OsuWriteResult output, WorkspaceSyncBaseline? previous)
    {
        var outputLines = ObjectLines(output.Text);
        var currentHeads = outputLines.Select((line, i) => (Key: ObjectKey(line), Index: i))
            .GroupBy(p => p.Key).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Index);
        var currentPlayable = new WorkspacePlayableComparison(output.ReadBack);
        var externalPlayable = new WorkspacePlayableComparison(external.Document);
        var exact = ObjectLines(output.Text).Select((line, i) => (line, Id: output.ObjectSources[i])).GroupBy(p => p.line)
            .Where(g => g.Select(p => p.Id).Distinct().Count() == 1).ToDictionary(g => g.Key, g => g.First().Id);
        var live = SourceIds(document).Select(p => p.Id).ToHashSet();
        var historical = previous is null ? new Dictionary<string, Guid>() : ObjectLines(previous.Text)
            .Select((line, i) => (Key: ObjectKey(line), Id: i < previous.ObjectSources.Count ? previous.ObjectSources[i] : Guid.Empty))
            .GroupBy(p => p.Key).Where(g => g.Count() == 1 && live.Contains(g.First().Id)).ToDictionary(g => g.Key, g => g.First().Id);
        return ObjectLines(external.Text).Select((line, i) => exact.TryGetValue(line, out var id) ? id
            : currentHeads.TryGetValue(ObjectKey(line), out int j) && SliderAttributes(outputLines[j]) == SliderAttributes(line)
                && currentPlayable.Equivalent(j, externalPlayable, i) ? output.ObjectSources[j]
            : historical.GetValueOrDefault(ObjectKey(line))).ToArray();
    }

    public static string Archive(WorkspaceSession session, string operation, bool deferProject = false)
    {
        string target = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(session.Directory)!, ".sync-history", session.Manifest.Id.ToString("N"), DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffff") + "-" + operation);
        Directory.CreateDirectory(target);
        foreach (string path in Directory.EnumerateFiles(session.Directory))
        {
            WorkspaceProject.RejectLinks(path);
            string copy = System.IO.Path.Combine(target, System.IO.Path.GetFileName(path));
            if (!deferProject && WorkspaceHistoryFile.Compressible(path)) WorkspaceHistoryFile.Write(copy, File.ReadAllBytes(path));
            else File.Copy(path, copy);
        }
        if (deferProject)
        {
            WorkspaceStoryboardAudioHistory.CaptureSaved(session, target);
            AtomicFile.Write(System.IO.Path.Combine(target, "saved.snapshot"), System.IO.Path.GetFullPath(session.Directory));
            WorkspaceStorage.RequestHistoryMaintenance(session);
            return target;
        }
        var saved = new BeatmapProject { Name = session.Manifest.Name, Notes = session.Manifest.Notes };
        var manifest = WorkspaceProject.ReadManifest(session.Directory);
        foreach (var entry in manifest.Difficulties)
        {
            if (System.IO.Path.GetFileName(entry.File) != entry.File) throw new InvalidDataException(L.Get("project.invalid"));
            saved.Difficulties.Add(new ProjectDifficulty { Id = entry.Id, Name = entry.Name, FaOnly = entry.FaOnly,
                Document = ProjectSerializer.ReadFile(System.IO.Path.Combine(session.Directory, entry.File)) });
        }
        WorkspaceHistoryFile.WriteProject(saved, System.IO.Path.Combine(target, "saved.catchproj"));
        WorkspaceStorage.RequestHistoryMaintenance(session);
        return target;
    }

    private static string? StoreAudio(string? path, string directory)
    {
        lock (WorkspaceProject.Gate)
        {
            string? hash = AudioHash(path);
            if (hash is null) return null;
            string target = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(directory)!, ".sync-history", "resources", hash);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            if (!File.Exists(target)) File.Copy(path!, target);
            if (WorkspaceProject.Hash(target) != hash) throw new IOException(L.Get("sync.resourceChanged"));
            // A newly captured baseline may not be published yet when maintenance runs.
            File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            return hash;
        }
    }
    public static string? AudioHash(string? path) => path is not null && File.Exists(path) ? WorkspaceProject.Hash(path) : null;
    public static string? LocalAudioVersion(WorkspaceDifficulty entry, MapDocument local, string directory)
    {
        lock (WorkspaceProject.Gate)
        {
            if (entry.Sync is not { } baseline || (baseline.AuthoringAudioHash ?? baseline.AudioHash) is not { } hash) return local.AudioPath;
            var original = ProjectSerializer.Read(baseline.Authoring, SnapshotPath(directory));
            if (!Paths.Equals(local.AudioPath, original.AudioPath) || AudioHash(local.AudioPath) == hash) return local.AudioPath;
            string resources = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(directory)!, ".sync-history", "resources");
            string stored = System.IO.Path.Combine(resources, hash);
            if (!File.Exists(stored) || WorkspaceProject.Hash(stored) != hash) throw new IOException(L.Get("sync.resourceChanged"));
            string playback = System.IO.Path.Combine(resources, "playback", hash + System.IO.Path.GetExtension(original.AudioPath ?? ".mp3"));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(playback)!);
            if (!File.Exists(playback)) File.Copy(stored, playback);
            else if (WorkspaceProject.Hash(playback) != hash)
            {
                playback = System.IO.Path.Combine(resources, "playback", Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(playback));
                File.Copy(stored, playback);
            }
            File.SetLastWriteTimeUtc(playback, DateTime.UtcNow);
            return playback;
        }
    }
    public static IEnumerable<(Guid Id, int Order)> SourceIds(MapDocument document) => document.Fruits.Select(f => (f.Id, f.SourceOrder))
        .Concat(document.Tracks.Select(f => (f.Id, f.SourceOrder))).Concat(document.ImportedSliders.Select(f => (f.Id, f.SourceOrder)))
        .Concat(document.BananaShowers.Select(f => (f.Id, f.SourceOrder)));

    public static string[] ObjectLines(string text)
    {
        bool objects = false, afterSpinner = false; var lines = new List<string>();
        foreach (string raw in text.Replace("\r", "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith('[')) { objects = line == "[HitObjects]"; continue; }
            if (objects && OsuBeatmapReader.IsDataLine(line))
            {
                string[] parts = NormalizeObject(line).Split(',');
                if (parts.Length > 3 && int.TryParse(parts[3], out int type))
                {
                    // These combo boundaries are implicit in Catch and made explicit by osu! saves.
                    if ((lines.Count == 0 || afterSpinner) && (type & 8) == 0) parts[3] = (type | 4).ToString(CultureInfo.InvariantCulture);
                    afterSpinner = (type & 8) != 0;
                }
                lines.Add(string.Join(',', parts));
            }
        }
        return lines.ToArray();
    }
    public static string ObjectSignature(string text) => Digest(string.Join("\n", ObjectLines(text)));
    public static string? OnlineIdentity(string text)
    {
        bool metadata = false; string? id = null, set = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith('[')) { metadata = line == "[Metadata]"; continue; }
            if (!metadata) continue;
            var parts = line.Split(':', 2); if (parts.Length != 2) continue;
            if (parts[0].Trim() == "BeatmapID") id = parts[1].Trim();
            if (parts[0].Trim() == "BeatmapSetID") set = parts[1].Trim();
        }
        return long.TryParse(id, out long mapId) && mapId > 0 && long.TryParse(set, out long setId) && setId > 0 ? setId + "/" + mapId : null;
    }
    public static void RebaseContext(MapDocument snapshot, MapDocument before, MapDocument after)
        => PrepareContextRebase(before, after)(snapshot);

    public static Action<MapDocument> PrepareContextRebase(MapDocument before, MapDocument after)
    {
        var oldFields = Fields(before); var newFields = Fields(after);
        var changes = oldFields.Keys.Concat(newFields.Keys).Distinct()
            .Where(key => oldFields.GetValueOrDefault(key) != newFields.GetValueOrDefault(key))
            .ToDictionary(key => key, key => newFields.GetValueOrDefault(key));
        string? source = after.SourcePath, replacementAudio = after.AudioPath;
        string path = source ?? before.SourcePath ?? System.IO.Path.Combine(Environment.CurrentDirectory, "map.osu");
        bool preserveAudio = Paths.Equals(before.AudioPath, replacementAudio);
        // One save rebases every undo snapshot; unchanged context needs no parsing or timing reconstruction.
        return snapshot =>
        {
            string? audio = snapshot.AudioPath;
            if (changes.Count > 0)
            {
                var fields = Fields(snapshot);
                foreach (var pair in changes) fields[pair.Key] = pair.Value;
                ApplyFields(snapshot, fields, path);
            }
            snapshot.SourcePath = source;
            snapshot.AudioPath = preserveAudio ? audio : replacementAudio;
        };
    }
    private static string NormalizeObject(string line)
    {
        string[] parts = line.Split(',');
        int type = parts.Length > 3 && int.TryParse(parts[3], out int flags) ? flags : 0;
        bool slider = parts.Length > 7 && (type & 2) != 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (i < 5 || i is 6 or 7 || i == 5 && (type & 8) != 0)
            {
                // osu! saves slider lengths with 15 significant digits. Compare that
                // representation so a save does not turn round-trip noise into edits.
                if (double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
                {
                    // stable truncates legacy object start/end times when saving.
                    if (i == 2 || i == 5 && (type & 8) != 0) n = Math.Truncate(n);
                    parts[i] = n.ToString(slider && i == 7 ? "G15" : "R", CultureInfo.InvariantCulture);
                }
            }
        }
        int count = parts.Length;
        if (slider)
        {
            string banks = count > 10 && parts[10].Length > 0 ? string.Join(':', parts[10].Split(':').Take(2)) : "0:0";
            if (count > 9 && parts[9].Split('|').All(edge => edge.Length == 0 || edge == banks)) parts[9] = "";
            if (count > 8 && parts[8].Split('|').All(edge => edge.Length == 0 || edge == parts[4])) parts[8] = "";
            if (count == 11 && parts[10] is "" or "0:0:0:0:") count--;
            while (count > 8 && count <= 10 && parts[count - 1].Length == 0) count--;
        }
        return string.Join(',', parts.Take(count));
    }
    private static bool SoundEditOnly(string before, string after, double sourceTime)
    {
        var left = before.Split(','); var right = after.Split(',');
        int type = int.Parse(left[3], CultureInfo.InvariantCulture) & 11;
        int geometryFields = type == 2 ? 8 : type == 8 ? 6 : 5;
        if (left.Length < geometryFields || right.Length < geometryFields) return false;
        for (int i = 0; i < geometryFields; i++)
        {
            if (i == 4 || left[i] == right[i]) continue;
            // Imported fractional heads may be rounded by an external editor. Integer edits remain exact.
            if (i == 2 && sourceTime != Math.Truncate(sourceTime)
                && double.TryParse(right[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double time)
                && time == Math.Round(sourceTime, MidpointRounding.AwayFromZero)) continue;
            return false;
        }
        return true;
    }

    private static string ObjectKey(string line)
    {
        var parts = line.Split(',');
        return parts.Length > 3 ? parts[2] + "/" + (int.Parse(parts[3], CultureInfo.InvariantCulture) & 11) : line;
    }

    private static string SliderAttributes(string line)
    {
        var parts = line.Split(',');
        return string.Join(',', parts.Where((_, i) => i is 3 or 4 || i >= 8));
    }

    private static (string[] Before, string[] After) AnchorKeys(string[] before, string[] after)
    {
        string WithoutCombo(string line)
        {
            var parts = line.Split(',');
            parts[3] = (int.Parse(parts[3], CultureInfo.InvariantCulture) & ~4).ToString(CultureInfo.InvariantCulture);
            return string.Join(',', parts);
        }
        var left = before.Select(WithoutCombo).ToArray();
        var right = after.Select(WithoutCombo).ToArray();
        var uniqueLeft = left.GroupBy(s => s).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
        var uniqueRight = right.GroupBy(s => s).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
        var implicitCombos = new HashSet<string>();
        foreach (var lines in new[] { before, after })
            for (int i = 0; i < lines.Length; i++)
                if ((int.Parse(lines[i].Split(',')[3], CultureInfo.InvariantCulture) & 8) == 0
                    && (i == 0 || (int.Parse(lines[i - 1].Split(',')[3], CultureInfo.InvariantCulture) & 8) != 0))
                {
                    string key = WithoutCombo(lines[i]);
                    // A deletion can make an unchanged object the new first object.
                    // Only unambiguous, otherwise identical objects can bridge that boundary.
                    if (uniqueLeft.Contains(key) && uniqueRight.Contains(key)) implicitCombos.Add(key);
                }
        return (before.Select((line, i) => implicitCombos.Contains(left[i]) ? left[i] : line).ToArray(),
            after.Select((line, i) => implicitCombos.Contains(right[i]) ? right[i] : line).ToArray());
    }

    private static readonly HashSet<string> SettingsSections = ["General", "Editor", "Metadata", "Difficulty", "Colours"];
    private static bool FieldEquals(string key, string? left, string? right, MapDocument? leftDocument = null, MapDocument? rightDocument = null)
    {
        if (left == right || key is "Editor/TimelineZoom" or "General/SampleSet") return true;
        if (key == "TimingPoints/") return TimingComparison(left) == TimingComparison(right);
        if (key == "Events/") return EventComparison(left) == EventComparison(right)
            || leftDocument is not null && rightDocument is not null
            && EventComparison(left, leftDocument) == EventComparison(right, rightDocument);
        return false;
    }

    private static string TimingComparison(string? value) => string.Join('\n', (value ?? "").Split('\n').Select(line =>
    {
        var parts = line.Split(',');
        for (int i = 0; i < Math.Min(2, parts.Length); i++)
            if (double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                parts[i] = number.ToString("G15", CultureInfo.InvariantCulture);
        return string.Join(',', parts);
    }));

    private static string EventComparison(string? value, MapDocument? document = null)
    {
        var events = new List<string>();
        var breaks = new List<(int Start, int End)>();
        foreach (string line in (value ?? "").Split('\n'))
        {
            if (!OsuBeatmapReader.IsDataLine(line.Trim())) continue;
            var parts = line.Trim().Split(',');
            if (parts.Length == 3 && parts[0].Trim() is "2" or "Break"
                && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int start)
                && int.TryParse(parts[2].Split("//", 2)[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int end))
                breaks.Add((start, end));
            else events.Add(line.TrimEnd('\r'));
        }
        if (document is not null && breaks.Count > 0)
        {
            var ends = OsuTimeline.ObjectIntervals(document, new ImportedSliderLengthCache()).Values.Select(i => i.End).Order().ToArray();
            for (int i = 0; i < breaks.Count; i++)
            {
                var period = breaks[i];
                int index = Array.BinarySearch(ends, (double)period.Start);
                if (index < 0) index = ~index - 1;
                // Older FA versions rounded the recovery boundary up. Recognize only that
                // derived boundary; a one-millisecond edit elsewhere remains a real edit.
                if (index >= 0 && Math.Ceiling(ends[index] + 200) == period.Start)
                    breaks[i] = (OsuTimeline.BreakStartAfter(ends[index]), period.End);
            }
        }
        // Break placement amongst storyboard comments/commands is not part of its interval.
        // Keep storyboard command order and indentation, and retain original text for resolution.
        return string.Join('\n', events.Concat(breaks.OrderBy(b => b.Start).ThenBy(b => b.End)
            .Select(b => FormattableString.Invariant($"2,{b.Start},{b.End}"))));
    }

    public static Dictionary<string, string?> Fields(MapDocument document)
    {
        var fields = new Dictionary<string, string?>();
        foreach (var section in document.OriginalSections.Where(s => s.Name is not ("HitObjects" or "TimingPoints" or "")))
        {
            if (SettingsSections.Contains(section.Name))
            {
                foreach (string line in section.Lines.Where(l => OsuBeatmapReader.IsDataLine(l.Trim())))
                {
                    string[] split = line.Split(':', 2);
                    if (split.Length == 2) fields[section.Name + "/" + split[0].Trim()] = split[1].Trim();
                }
            }
            else fields[section.Name + "/"] = string.Join("\n", section.Lines);
        }
        // Older authoring snapshots can omit General; context reconstruction still needs Catch mode.
        fields.TryAdd("General/Mode", "2");
        fields.TryAdd("Metadata/Title", document.Name);
        fields["Difficulty/ApproachRate"] = document.ApproachRate.ToString("R", CultureInfo.InvariantCulture);
        fields["Difficulty/CircleSize"] = document.CircleSize.ToString("R", CultureInfo.InvariantCulture);
        fields["Difficulty/SliderMultiplier"] = document.EffectiveSliderMultiplier.ToString("R", CultureInfo.InvariantCulture);
        fields["Difficulty/SliderTickRate"] = document.SliderTickRate.ToString("R", CultureInfo.InvariantCulture);
        fields["Editor/DistanceSpacing"] = document.DistanceSpacing.ToString("R", CultureInfo.InvariantCulture);
        IEnumerable<TimingPoint> timing = document.TimingPoints;
        if (document.TimingPoints.Count == 0)
            timing = [new TimingPoint { TimeMs = document.TimingOffsetMs, BeatLengthMs = document.BeatLengthMs }];
        fields["TimingPoints/"] = WorkspaceTimingSynchronization.Text(WorkspaceTimingSynchronization.Normalize(timing));
        if (document.LegacySliderTicks) fields["Format/Version"] = "7";
        return fields;
    }
    private static void ApplyFields(MapDocument target, Dictionary<string, string?> fields, string path)
    {
        bool legacyTicks = fields.GetValueOrDefault("Format/Version") == "7";
        var text = new StringBuilder(legacyTicks ? "osu file format v7\n" : "osu file format v14\n");
        foreach (var group in fields.Where(p => p.Value is not null && p.Key != "Format/Version").GroupBy(p => p.Key.Split('/')[0]))
        {
            text.Append('[').Append(group.Key).Append("]\n");
            foreach (var pair in group) text.Append(pair.Key[(pair.Key.IndexOf('/') + 1)..] is { Length: > 0 } key ? key + ":" + pair.Value : pair.Value).Append('\n');
        }
        var parsed = OsuBeatmapReader.Read(text.ToString(), path);
        target.OriginalSections.Clear(); target.OriginalSections.AddRange(parsed.OriginalSections);
        target.Name = parsed.Name; target.ApproachRate = parsed.ApproachRate; target.CircleSize = parsed.CircleSize;
        if (target.EffectiveSliderMultiplier != parsed.SliderMultiplier)
        { target.SliderMultiplierOverride = null; target.SliderMultiplier = parsed.SliderMultiplier; }
        target.SliderTickRate = parsed.SliderTickRate; target.DistanceSpacing = parsed.DistanceSpacing;
        target.LegacySliderTicks = parsed.LegacySliderTicks;
        target.TimingPoints.Clear(); target.TimingPoints.AddRange(parsed.TimingPoints);
        target.BeatLengthMs = parsed.BeatLengthMs; target.TimingOffsetMs = parsed.TimingOffsetMs;
        target.AudioPath = parsed.AudioPath;
    }
}
