using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Core;

public enum BeatmapVersionState { Current, Available, Local, Different, Unavailable }

public sealed record LibraryBeatmapVersion(LibraryMap Row, LibraryMap Source, BeatmapVersionState State,
    string LocalHash, string OnlineChecksum)
{
    public bool CanUpdate => State is BeatmapVersionState.Available or BeatmapVersionState.Different;
}

public sealed class LibraryBeatmapUpdates(HttpClient? client = null, TimeProvider? clock = null, Action<string>? log = null)
{
    private readonly OsuBeatmapWeb web = new(client, clock ?? TimeProvider.System, log);
    public (int Status, int Seconds)? Pause => web.Pause;
    private sealed record Page(DateTimeOffset Expires, Dictionary<long, string> Checksums);
    private Dictionary<long, Page> pages = [];

    // An in-flight response can only populate the cache it started with.
    public void Refresh() => Interlocked.Exchange(ref pages, []);

    // A site-wide pause defers the comparison. It must not create a negative cache entry for any set.
    public async Task<LibraryBeatmapVersion[]?> CheckAsync(string workspace, IReadOnlyList<LibraryMap> rows, CancellationToken token,
        bool refresh = false)
    {
        if (Pause is not null) return null;
        var cache = Volatile.Read(ref pages);
        var files = new List<(LibraryMap Row, LibraryMap Source)>();
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            if (row.ExternalMissing || row.ReferenceSearching) continue;
            string path = row.LinkedOsuPath ?? row.Path;
            if (!Path.GetExtension(path).Equals(".osu", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                WorkspaceProject.RejectLinks(path);
                if (LibraryDatabase.ReadMetadata(path) is { BeatmapId: > 0, BeatmapSetId: > 0 } source)
                    files.Add((row, source));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { }
        }
        var result = new List<LibraryBeatmapVersion>();
        foreach (var set in files.GroupBy(f => f.Source.BeatmapSetId))
        {
            token.ThrowIfCancellationRequested();
            if (refresh || !cache.TryGetValue(set.Key, out var page) || page.Expires <= DateTimeOffset.UtcNow)
            {
                try
                {
                    var hashes = await web.Checksums(set.Key, token).ConfigureAwait(false);
                    if (!set.Any(f => hashes.ContainsKey(f.Source.BeatmapId)))
                        log?.Invoke($"Library beatmapsets/{set.Key} no matching IDs among {hashes.Count} online checksums");
                    page = new(DateTimeOffset.UtcNow.AddMinutes(15), hashes);
                }
                catch (Exception e) when (e is HttpRequestException or IOException or JsonException or InvalidDataException
                    or InvalidOperationException or KeyNotFoundException or FormatException or OperationCanceledException or System.Text.RegularExpressions.RegexMatchTimeoutException)
                {
                    token.ThrowIfCancellationRequested();
                    if (Pause is not null) return null;
                    if (e is not HttpRequestException { StatusCode: not null })
                    {
                        string reason = e switch
                        {
                            HttpRequestException http => http.HttpRequestError.ToString(),
                            OperationCanceledException => "timeout",
                            _ => e.GetType().Name
                        };
                        log?.Invoke($"Library beatmapsets/{set.Key} check failed ({reason})");
                    }
                    page = new(DateTimeOffset.UtcNow.AddMinutes(2), []);
                }
                if (cache.Count >= 512) cache.Remove(cache.Keys.First());
                cache[set.Key] = page;
            }
            foreach (var (row, source) in set)
            {
                token.ThrowIfCancellationRequested();
                if (page.Checksums.TryGetValue(source.BeatmapId, out var checksum))
                {
                    try
                    {
                        byte[] bytes = ReadLocal(source.Path);
                        string local = Convert.ToHexString(MD5.HashData(bytes));
                        string? previous = LastMatch(workspace, source, local == checksum ? local : null);
                        var state = local == checksum ? BeatmapVersionState.Current
                            : previous == local ? BeatmapVersionState.Available
                            : previous == checksum ? BeatmapVersionState.Local : BeatmapVersionState.Different;
                        result.Add(new(row, source, state, Convert.ToHexString(SHA256.HashData(bytes)), checksum));
                        continue;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
                }
                result.Add(new(row, source, BeatmapVersionState.Unavailable, "", ""));
            }
        }
        return result.ToArray();
    }

    // Only an observed match establishes direction. Rechecking a mismatch never makes it safe to preselect.
    private static string? LastMatch(string workspace, LibraryMap source, string? match)
    {
        string key = WorkspaceSynchronization.Digest($"{source.BeatmapSetId}/{source.BeatmapId}/{source.Path}");
        string directory = Path.Combine(workspace, "Cache", "BeatmapVersions");
        string path = Path.Combine(directory, key + ".json");
        try
        {
            WorkspaceProject.RejectLinks(path);
            string? previous = new FileInfo(path) is { Exists: true, Length: < 128 }
                ? JsonSerializer.Deserialize<string>(File.ReadAllText(path)) : null;
            if (match is not null && match != previous)
            {
                Directory.CreateDirectory(directory);
                AtomicFile.Write(path, JsonSerializer.Serialize(match));
            }
            return previous;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static byte[] ReadLocal(string path)
    {
        WorkspaceProject.RejectLinks(path);
        using var stream = File.OpenRead(path);
        if (stream.Length > OsuBeatmapReader.MaximumFileBytes) throw new InvalidDataException(L.Get("core.reader.fileLimit"));
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    public async Task ApplyAsync(string workspace, IReadOnlyList<LibraryBeatmapVersion> selected, CancellationToken token, bool forceLocal = false)
    {
        var staged = new Dictionary<string, string>(WorkspaceSynchronization.Paths);
        string backup = Path.Combine(workspace, ".sync-history", "beatmap-updates", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var item in selected)
            {
                var source = item.Source;
                bool allowed = forceLocal ? selected.Count == 1 && item.State == BeatmapVersionState.Local : item.CanUpdate;
                if (!allowed || staged.ContainsKey(source.Path)) throw new InvalidDataException(L.Get("library.setChanged"));
                VerifyTarget(item);
                byte[] bytes = await web.Download(source.BeatmapId, token).ConfigureAwait(false);
                if (Convert.ToHexString(MD5.HashData(bytes)) != item.OnlineChecksum)
                {
                    pages.Remove(source.BeatmapSetId);
                    throw new InvalidDataException(L.Get("library.setChanged"));
                }
                var document = OsuBeatmapReader.Read(new UTF8Encoding(false, true).GetString(bytes), source.Path, inferDuration: false);
                if (OsuBeatmapReader.Setting(document, "Metadata", "BeatmapID") != source.BeatmapId.ToString()
                    || OsuBeatmapReader.Setting(document, "Metadata", "BeatmapSetID") != source.BeatmapSetId.ToString()
                    || (OsuBeatmapReader.Setting(document, "General", "Mode") ?? "0") != source.Mode.ToString())
                    throw new InvalidDataException(L.Get("library.setChanged"));
                WorkspaceProject.RejectLinks(source.Path);
                string temp = Path.Combine(source.Directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    staged.Add(source.Path, temp);
                    stream.Write(bytes);
                }
            }

            token.ThrowIfCancellationRequested();
            lock (WorkspaceProject.Gate)
            {
                WorkspaceProject.RejectLinks(backup);
                Directory.CreateDirectory(backup);
                foreach (var item in selected)
                {
                    VerifyTarget(item);
                    string copy = Path.Combine(backup, Path.GetFileName(item.Source.Path));
                    if (File.Exists(copy)) copy = Path.Combine(backup, $"{item.Source.BeatmapId}-{Guid.NewGuid():N}.osu");
                    File.Copy(item.Source.Path, copy);
                    if (WorkspaceProject.Hash(copy) != item.LocalHash) throw new IOException(L.Get("library.setChanged"));
                }
                foreach (var item in selected)
                {
                    VerifyTarget(item);
                    File.Move(staged[item.Source.Path], item.Source.Path, overwrite: true);
                    LastMatch(workspace, item.Source, item.OnlineChecksum);
                }
            }
        }
        finally
        {
            foreach (string path in staged.Values)
                try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void VerifyTarget(LibraryBeatmapVersion item)
    {
        var source = item.Source;
        WorkspaceProject.RejectLinks(source.Path);
        OsuExportFile.ValidatePath(source.Path);
        if (item.Row.LinkedOsuPath is not null)
        {
            var manifest = WorkspaceProject.ReadManifest(item.Row.Directory, includeSync: false);
            if (!manifest.Difficulties.Any(d => !d.FaOnly && d.File == Path.GetFileName(item.Row.Path)
                && WorkspaceSynchronization.Paths.Equals(WorkspaceSynchronization.Target(d), source.Path)))
                throw new IOException(L.Get("library.setChanged"));
        }
        if (!source.Path.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)
            || source.BeatmapId <= 0 || source.BeatmapSetId <= 0
            || !WorkspaceSynchronization.Paths.Equals(item.Row.LinkedOsuPath ?? item.Row.Path, source.Path)
            || WorkspaceProject.Hash(source.Path) != item.LocalHash
            || LibraryDatabase.ReadMetadata(source.Path) is not { } current || current.BeatmapId != source.BeatmapId
            || current.BeatmapSetId != source.BeatmapSetId || current.Mode != source.Mode)
            throw new IOException(L.Get("library.setChanged"));
    }
}
