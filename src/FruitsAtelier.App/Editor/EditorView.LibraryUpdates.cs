using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    internal LibraryBeatmapUpdates? BeatmapUpdates { get; set; }
    private LibraryBeatmapUpdates? ActiveBeatmapUpdates => LibrarySettings.CheckBeatmapUpdates ? BeatmapUpdates : null;
    private const int VersionCheckDelayMs = 200;
    private static bool HasOnlineDifficulties(LibrarySetRow row) => row.HasOnlineDifficulties ?? row.Map.CanCheckOnline;
    private readonly List<LibrarySetRow> visibleUpdateRows = [];
    private readonly List<(Rect Bounds, LibraryBeatmapVersion File)> localUpdateRows = [];
    private readonly record struct VersionKey(string Workspace, string Directory, long SetId, int Count, int Missing, string Query, string? Collection);
    // A linked project has a Songs folder key in All songs and a project key in Favourites.
    private VersionKey KeyFor(LibrarySetRow row)
    {
        var collection = libraryTransition is { } previous ? previous.OsuCollection : IsOsuCollection ? libraryCollection : null;
        string query = libraryTransition?.Query ?? libraryBrowserQuery;
        return new(LibrarySettings.Workspace, row.Map.ProjectPath ?? row.Map.Directory, row.Map.BeatmapSetId, row.Count, row.MissingCount,
            row.Map.ProjectPath is null || collection is not null ? query : "", collection);
    }
    private readonly Dictionary<VersionKey, VersionCheck> libraryVersions = [];
    private sealed record VersionCheck(LibraryBeatmapVersion[] Files, DateTime Expires, bool PreviewOnly)
    {
        public Dictionary<string, LibraryBeatmapVersion> ByPath { get; } = Files.ToDictionary(f => f.Row.Path);
        public int Available { get; } = Files.Count(f => f.State == BeatmapVersionState.Available);
        public int Different { get; } = Files.Count(f => f.State == BeatmapVersionState.Different);
        public int Current { get; } = Files.Count(f => f.State == BeatmapVersionState.Current);
        public bool Local { get; } = Files.Any(f => f.State == BeatmapVersionState.Local);
    }
    private float versionCheckScroll = float.NaN;
    private DateTime versionCheckAfter;
    private DateTime preloadCheckAfter;
    private CancellationTokenSource? versionCancellation;
    private Task<VersionCheck?>? versionTask;
    private VersionKey? checkingRow, requestedCheck;
    private bool manualCheck, preloadingCheck;
    private LibraryBeatmapVersion[]? updateChoices;
    private readonly HashSet<LibraryBeatmapVersion> checkedUpdates = [];
    private int updatePage;
    private Task? applyingUpdates;
    private bool deferUpdatedProjectSync;
    private int updatedFileCount;
    private DateTime updateNoticeUntil;

    private void PauseVersionChecks()
    {
        requestedCheck = null;
        versionCancellation?.Cancel();
        versionCheckAfter = DateTime.UtcNow.AddMilliseconds(VersionCheckDelayMs);
    }

    // A pointer press or a tab handoff delays dispatch without removing the visible queue.
    private bool ShowQueuedVersionChecks => !librarySettingsOpen && !DiscardConfirmationVisible
        && !collectionDialogOpen && !SongSetupVisible && !LibraryOpening
        && (libraryTransition is not null || libraryResultsReady && libraryBrowserQuery == libraryQuery);

    private bool CanCheckVersions => ShowQueuedVersionChecks && !libraryPointerActive && libraryBrowser is { } browser
        && (!browser.IsPreview || !libraryMyMapsOnly && !IsOsuCollection && string.IsNullOrWhiteSpace(libraryQuery));

    private void CheckVisibleVersions(int lastRow, int preloadEnd)
    {
        if (ActiveBeatmapUpdates is not { } client) return;
        if (!CanCheckVersions || libraryBrowser is not { } browser)
        {
            if (libraryBrowser is null || libraryBrowserQuery != libraryQuery || !libraryResultsReady)
                PauseVersionChecks();
            versionCheckAfter = DateTime.UtcNow.AddMilliseconds(VersionCheckDelayMs);
            return;
        }
        var now = DateTime.UtcNow;
        if (versionCheckScroll != libraryScroll)
        {
            versionCheckScroll = libraryScroll;
            versionCheckAfter = now.AddMilliseconds(VersionCheckDelayMs);
        }
        if (versionTask is { } task)
        {
            var cancellation = versionCancellation!;
            bool relevant = manualCheck && browser.Selected is { } selected && KeyFor(selected) == checkingRow
                || visibleUpdateRows.Any(r => KeyFor(r) == checkingRow);
            if (!relevant && !visibleUpdateRows.Any(r => VersionsFor(r) is null))
                for (int i = lastRow + 1; !relevant && i <= preloadEnd; i++)
                    relevant = browser.Get(i) is { Header: null } row && KeyFor(row) == checkingRow;
            if (!relevant) cancellation.Cancel();
            if (!task.IsCompleted) return;
            if (preloadingCheck) preloadCheckAfter = now.AddSeconds(3);
            var result = task.IsCompletedSuccessfully ? task.Result : new VersionCheck([], now.AddMinutes(2), browser.IsPreview);
            if (!task.IsCanceled && !cancellation.IsCancellationRequested && result is not null)
            {
                var completedKey = checkingRow!.Value;
                if (manualCheck && completedKey.SetId > 0)
                    foreach (var cachedKey in libraryVersions.Keys.Where(k => k.SetId == completedKey.SetId).ToArray())
                        libraryVersions.Remove(cachedKey);
                if (libraryVersions.Count >= 256) libraryVersions.Remove(libraryVersions.Keys.First());
                libraryVersions[completedKey] = result;
            }
            ReleaseVersionCheck();
        }
        if (client.Pause is not null) return;
        LibrarySetRow? next = requestedCheck is { } key && browser.Selected is { } target && KeyFor(target) == key ? target : null;
        requestedCheck = null;
        manualCheck = next is not null;
        preloadingCheck = false;
        if (!manualCheck && now < versionCheckAfter) return;
        // Never walk an entire cached page. A selection can outlive its visible card.
        if (!manualCheck)
        {
            foreach (var row in visibleUpdateRows)
            {
                if (VersionsFor(row) is not null) continue;
                next ??= row;
                if (row.Key == browser.Selected?.Key) { next = row; break; }
            }
        }
        if (next is null && now >= preloadCheckAfter)
        {
            for (int i = lastRow + 1; i <= preloadEnd; i++)
            {
                if (browser.Get(i) is not { Header: null } row || !HasOnlineDifficulties(row) || VersionsFor(row) is not null) continue;
                next = row;
                preloadingCheck = true;
                break;
            }
        }
        if (next is null) return;
        checkingRow = KeyFor(next);
        versionCancellation = new();
        var token = versionCancellation.Token;
        string workspace = LibrarySettings.Workspace;
        bool refresh = manualCheck;
        bool includeStandard = LibrarySettings.ScanStandardMaps;
        versionTask = Task.Run(async () =>
        {
            var rows = browser.VersionSources(next, includeStandard);
            var files = await client.CheckAsync(workspace, rows, token, refresh);
            if (files is null) return null;
            bool failed = files.Any(v => v.State == BeatmapVersionState.Unavailable);
            // The manifest may omit extra Songs files. FA-only difficulties still count as listed rows.
            return new VersionCheck(files, DateTime.UtcNow.AddMinutes(failed ? 2 : 15), browser.IsPreview && rows.Count != next.Count);
        }, token);
    }

    private uint UpdateColour => LightEditorTheme ? 0x1661A8u : 0x85C9FFu;
    private uint MatchedColour => LightEditorTheme ? 0x107344u : 0x80DEA6u;

    private static void DrawLibrarySpinner(ICanvas c, float x, float y, uint colour)
    {
        float angle = Environment.TickCount64 % 1000 * (MathF.Tau / 1000);
        for (int i = 0; i < 8; i++)
        {
            var (sin, cos) = MathF.SinCos(angle + i * MathF.Tau / 8);
            c.Circle(x + 5 * cos, y + 5 * sin, 1.25f, colour, opacity: .16f + i * .12f);
        }
    }

    private VersionCheck? VersionsFor(LibrarySetRow row)
        => ActiveBeatmapUpdates is not null && HasOnlineDifficulties(row) && libraryVersions.TryGetValue(KeyFor(row), out var check) && check.Expires > DateTime.UtcNow
            && (!check.PreviewOnly || DisplayedLibrary is { IsPreview: true })
            ? check : null;

    private bool CheckingVersion(LibrarySetRow row) => requestedCheck == KeyFor(row)
        || checkingRow == KeyFor(row) && versionCancellation is { IsCancellationRequested: false };

    private void LibraryActionButton(ICanvas c, Rect rect, string text, Action action, bool enabled = true)
    {
        c.Fill(rect, Surface, 4);
        Button(c, rect, text, action, enabled: enabled,
            fontSize: Math.Clamp(12 * (rect.Width - 16) / Math.Max(1, c.MeasureText(text, 12)), 10, 12));
        c.Stroke(rect, enabled ? UpdateColour : Grid, radius: 4);
    }

    private void DrawCheckButton(ICanvas c, float x, LibrarySetRow group)
    {
        var rect = new Rect(x, 272, 126, 38);
        bool checking = CheckingVersion(group);
        bool enabled = !checking && CanCheckVersions && HasOnlineDifficulties(group) && BeatmapUpdates?.Pause is null;
        string text = L.Get(checking ? "library.beatmap.checking" : "library.beatmap.check");
        LibraryActionButton(c, rect, text, () =>
        {
            if (libraryBrowser?.Selected?.Key != group.Key || CheckingVersion(group)) return;
            versionCancellation?.Cancel();
            requestedCheck = KeyFor(group);
        }, enabled);
    }

    private void InvalidateVersions(string directory)
    {
        foreach (var key in libraryVersions.Where(p => WorkspaceSynchronization.Paths.Equals(p.Key.Directory, directory)
            || p.Value.Files.Any(f => WorkspaceSynchronization.Paths.Equals(f.Source.Directory, directory))).Select(p => p.Key).ToArray())
            libraryVersions.Remove(key);
    }

    private void DrawVersionCount(ICanvas c, LibrarySetRow row, string count, float x, float y, float available)
    {
        bool checking = CheckingVersion(row);
        var check = checking ? null : VersionsFor(row);
        if (check is not null && check.Available + check.Different > 0)
        {
            string? updates = check.Available > 0 ? L.Get("library.beatmap.availableCount", check.Available) : null;
            string? different = check.Different > 0 ? L.Get("library.beatmap.differentCount", check.Different) : null;
            float updateWidth = updates is null ? 0 : c.MeasureText(updates, 11) + 12;
            float differentWidth = different is null ? 0 : c.MeasureText(different, 11) + 12;
            float offset = Math.Min(c.MeasureText(count, 11) + 2, Math.Max(available / 3, available - updateWidth - differentWidth));
            if (updates is not null) c.Text(updates, x + offset + 10, y, 11, UpdateColour, Math.Max(0, available - offset - 10));
            if (different is not null && available > offset + updateWidth + 10)
                c.Text(different, x + offset + updateWidth + 10, y, 11, Gold, available - offset - updateWidth - 10);
            available = offset;
        }
        else if (ActiveBeatmapUpdates is { } client && HasOnlineDifficulties(row) && check is not { Files.Length: 0 })
        {
            bool pending = checking || check is null && ShowQueuedVersionChecks && client.Pause is null;
            var (label, colour) = check switch
            {
                null when checking => (L.Get("library.beatmap.checking"), UpdateColour),
                null => (L.Get("library.beatmap.unchecked"), Muted),
                { Local: true } => (L.Get("library.beatmap.local"), Gold),
                { Current: > 0 } => (check.Current == check.Files.Length ? L.Get("library.beatmap.current")
                    : L.Get("library.beatmap.currentCount", check.Current, check.Files.Length), MatchedColour),
                _ => (L.Get("library.beatmap.unavailable"), Muted)
            };
            float icon = pending || check is { Current: > 0, Local: false } ? 17 : 0;
            float offset = Math.Min(c.MeasureText(count, 11), Math.Max(available / 3, available - c.MeasureText(label, 11) - icon - 12));
            float left = x + offset + 12;
            if (pending) DrawLibrarySpinner(c, left + 6, y + 7, checking ? UpdateColour : Muted);
            else if (icon > 0)
            {
                c.Line(left, y + 7, left + 4, y + 11, colour, 1.7f);
                c.Line(left + 4, y + 11, left + 11, y + 3, colour, 1.7f);
            }
            c.Text(label, left + icon, y, 11, colour, Math.Max(0, available - offset - icon - 12));
            available = offset;
        }
        c.Text(count, x, y, 11, Accent, available);
    }

    private VersionCheck? SelectedVersions => DisplayedLibrary?.Selected is { } selected ? VersionsFor(selected) : null;
    private bool ShowUpdateButton => SelectedVersions is { } status && status.Available + status.Different > 0;

    private void DrawUpdateButton(ICanvas c, float x, LibrarySetRow row)
    {
        if (SelectedVersions is not { } status || !ShowUpdateButton) return;
        LibraryActionButton(c, new(x, 318, 288, 38), L.Get("library.beatmap.review", status.Available + status.Different),
            () => ReviewUpdates(row, status), !SynchronizationBusy && !CheckingVersion(row) && BeatmapUpdates?.Pause is null);
    }

    private bool ShowLocalUpdateMenu(float x, float y)
    {
        var file = localUpdateRows.FirstOrDefault(r => r.Bounds.Contains(x, y)).File;
        if (file is null || libraryBrowser?.Selected is not { } row || SelectedVersions is not { } status
            || status.ByPath.GetValueOrDefault(file.Row.Path) != file) return false;
        libraryField = -1;
        libraryClickedCard = null;
        contextItems.Add(new(L.Get("library.beatmap.force"), () => ReviewUpdates(row, status, file),
            !SynchronizationBusy && !CheckingVersion(row) && BeatmapUpdates?.Pause is null));
        contextBounds = new(Math.Clamp(x, 0, width - 270), Math.Clamp(y, 64, height - ContextMenuHeight), 270, ContextMenuHeight);
        return true;
    }

    private void ReviewUpdates(LibrarySetRow row, VersionCheck status, LibraryBeatmapVersion? local = null)
    {
        if (DiscardConfirmationVisible || SynchronizationBusy || CheckingVersion(row) || libraryBrowser?.Selected?.Key != row.Key
            || SelectedVersions != status || ActiveBeatmapUpdates is not { Pause: null } client) return;
        PauseVersionChecks();
        libraryClickedCard = null;
        updateChoices = local is null ? status.Files.Where(v => v.CanUpdate).ToArray() : [local];
        updatePage = 0;
        checkedUpdates.Clear();
        foreach (var item in updateChoices)
            if (item.State == BeatmapVersionState.Available || item == local) checkedUpdates.Add(item);
        string workspace = LibrarySettings.Workspace;
        ShowDiscardConfirmation(answer =>
        {
            if (answer != 7 || checkedUpdates.Count == 0) { updateChoices = null; checkedUpdates.Clear(); return; }
            var selected = checkedUpdates.ToArray();
            Task? pending = versionTask;
            applyingUpdates = Task.Run(async () =>
            {
                if (pending is not null) await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                await client.ApplyAsync(workspace, selected, CancellationToken.None, forceLocal: local is not null);
            });
        });
    }

    private void ReleaseVersionCheck()
    {
        _ = versionTask?.Exception;
        versionCancellation?.Dispose();
        versionCancellation = null; versionTask = null; checkingRow = null;
    }

    private void PumpBeatmapUpdates()
    {
        if (versionCancellation is { IsCancellationRequested: true } && versionTask is { IsCompleted: true })
            ReleaseVersionCheck();
        if (applyingUpdates is not { IsCompleted: true } task) return;
        applyingUpdates = null; updateChoices = null;
        foreach (var item in checkedUpdates)
        {
            libraryPendingDirectories.Add(item.Source.Directory);
            InvalidateVersions(item.Source.Directory);
            if (WorkspaceSession?.Manifest.Difficulties.Any(d =>
                WorkspaceSynchronization.Paths.Equals(WorkspaceSynchronization.Target(d), item.Source.Path)) == true)
                deferUpdatedProjectSync = true;
        }
        InvalidateLibraryRatings();
        PumpPendingLibraryScan();
        try
        {
            task.GetAwaiter().GetResult();
            updatedFileCount = checkedUpdates.Count;
            updateNoticeUntil = DateTime.UtcNow.AddSeconds(5);
        }
        catch (Exception error)
        {
            ShowError(L.Get("library.beatmap.failed", string.Join(", ", checkedUpdates.Select(v => v.Row.Difficulty)))
                + Environment.NewLine + L.Reformat(error.Message));
        }
        checkedUpdates.Clear(); hits.Clear();
    }

    private static string VersionLabel(BeatmapVersionState state) => state switch
    {
        BeatmapVersionState.Current => L.Get("library.beatmap.current"),
        BeatmapVersionState.Available => L.Get("library.beatmap.available"),
        BeatmapVersionState.Local => L.Get("library.beatmap.local"),
        BeatmapVersionState.Different => L.Get("library.beatmap.different"),
        _ => L.Get("library.beatmap.unavailable")
    };

    private void DrawBeatmapUpdateConfirmation(ICanvas c)
    {
        var choices = updateChoices!;
        bool busy = applyingUpdates is not null;
        float w = Math.Min(640, width - 32), x = (width - w) / 2, inner = w - 48;
        int perPage = Math.Clamp((int)(height - 248) / 40, 1, 9);
        int pages = (choices.Length + perPage - 1) / perPage;
        updatePage = Math.Min(updatePage, pages - 1);
        float h = 164 + Math.Min(choices.Length, perPage) * 40 + (pages > 1 ? 40 : 0);
        float y = (height - h) / 2;
        c.Fill(new(0, 0, width, height), Background, opacity: .65f);
        c.Fill(new(x, y, w, h), Panel, 8);
        c.Stroke(new(x, y, w, h), Accent, 2, 8);
        string prompt = L.Get(busy ? "library.beatmap.busy" : choices[0].State == BeatmapVersionState.Local
            ? "library.beatmap.forcePrompt" : "library.beatmap.prompt");
        c.Text(prompt, x + 24, y + 20, Math.Min(17, 17 * inner / Math.Max(1, c.MeasureText(prompt, 17, true))), Foreground, inner, true);
        c.Text(DisplayMetadata(choices[0].Row.Title, choices[0].Row.TitleUnicode), x + 24, y + 50, 14, Muted, inner);
        float top = y + 81;
        foreach (var item in choices.Skip(updatePage * perPage).Take(perPage))
        {
            var row = new Rect(x + 24, top, inner, 38);
            bool safe = item.State == BeatmapVersionState.Available;
            if (row.Contains(mouseX, mouseY) && !busy) c.Fill(row, HoverSurface, 4);
            string label = VersionLabel(item.State);
            float statusWidth = Math.Min(inner * .48f, c.MeasureText(label, 12) + 12);
            DrawTestplayCheckbox(c, row with { Width = inner - statusWidth }, item.Row.Difficulty, checkedUpdates.Contains(item),
                () => { if (!checkedUpdates.Remove(item)) checkedUpdates.Add(item); });
            c.Text(label, row.Right - statusWidth, top + 10, 12, safe ? UpdateColour : Gold, statusWidth);
            top += 40;
        }
        if (pages > 1)
        {
            Button(c, new(x + 24, top, 40, 32), "‹", () => updatePage--, enabled: updatePage > 0);
            c.Text($"{updatePage + 1} / {pages}", x + 76, top + 7, 13, Foreground, 96);
            Button(c, new(x + 174, top, 40, 32), "›", () => updatePage++, enabled: updatePage < pages - 1);
        }
        float buttonWidth = (inner - 16) / 2;
        Button(c, new(x + 24, y + h - 64, buttonWidth, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true, !busy);
        Button(c, new(x + w / 2 + 8, y + h - 64, buttonWidth, 40), L.Get("library.beatmap.confirm", checkedUpdates.Count),
            () => AnswerDiscard(7), enabled: !busy && checkedUpdates.Count > 0);
        if (busy) hits.Clear();
    }
}
