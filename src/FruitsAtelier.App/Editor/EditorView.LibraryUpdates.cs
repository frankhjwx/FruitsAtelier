using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    internal LibraryBeatmapUpdates? BeatmapUpdates { get; set; }
    private readonly List<LibrarySetRow> visibleUpdateRows = [];
    private readonly Dictionary<string, VersionCheck> libraryVersions = [];
    private sealed record VersionCheck(LibraryBeatmapVersion[] Files, DateTime Expires)
    {
        public Dictionary<string, BeatmapVersionState> States { get; } = Files.ToDictionary(f => f.Row.Path, f => f.State);
        public int Available { get; } = Files.Count(f => f.State == BeatmapVersionState.Available);
        public int Different { get; } = Files.Count(f => f.State == BeatmapVersionState.Different);
    }
    private LibraryBrowser? versionBrowser;
    private float versionCheckScroll;
    private DateTime versionCheckAfter;
    private DateTime preloadCheckAfter;
    private CancellationTokenSource? versionCancellation;
    private Task<LibraryBeatmapVersion[]>? versionTask;
    private LibrarySetRow? checkingRow;
    private LibraryBeatmapVersion[]? updateChoices;
    private readonly HashSet<LibraryBeatmapVersion> checkedUpdates = [];
    private int updatePage;
    private Task? applyingUpdates;
    private bool deferUpdatedProjectSync;
    private int updatedFileCount;
    private DateTime updateNoticeUntil;

    private void PauseVersionChecks()
    {
        versionCancellation?.Cancel();
        versionCheckAfter = DateTime.UtcNow.AddMilliseconds(500);
    }

    private void CheckVisibleVersions(int lastRow, int preloadEnd)
    {
        if (BeatmapUpdates is not { } client) return;
        if (libraryBrowser is not { IsPreview: false } browser || librarySettingsOpen || DiscardConfirmationVisible
            || collectionDialogOpen || SongSetupVisible || libraryPointerActive || LibraryOpening || searchTask is not null
            || libraryBrowserQuery != libraryQuery || !libraryResultsReady)
        {
            PauseVersionChecks();
            return;
        }
        if (versionBrowser != browser || versionCheckScroll != libraryScroll)
        {
            if (versionBrowser != browser) libraryVersions.Clear();
            versionBrowser = browser;
            versionCheckScroll = libraryScroll;
            PauseVersionChecks();
        }
        var now = DateTime.UtcNow;
        if (versionTask is { } task)
        {
            if (!visibleUpdateRows.Contains(checkingRow!) && (checkingRow!.Index <= lastRow || checkingRow.Index > preloadEnd))
                versionCancellation!.Cancel();
            if (!task.IsCompleted) return;
            if (!versionCancellation!.IsCancellationRequested)
            {
                var files = task.IsCompletedSuccessfully ? task.Result : [];
                if (libraryVersions.Count >= 256) libraryVersions.Remove(libraryVersions.Keys.First());
                bool failed = !task.IsCompletedSuccessfully || files.Any(v => v.State == BeatmapVersionState.Unavailable);
                libraryVersions[checkingRow!.Key] = new(files, now.AddMinutes(failed ? 2 : 15));
            }
            _ = task.Exception;
            versionCancellation.Dispose();
            versionCancellation = null; versionTask = null; checkingRow = null;
        }
        if (now < versionCheckAfter) return;
        // Never walk an entire cached page. A selection can outlive its visible card.
        LibrarySetRow? next = null;
        foreach (var row in visibleUpdateRows)
        {
            if (libraryVersions.TryGetValue(row.Key, out var check) && check.Expires > now) continue;
            next ??= row;
            if (row.Key == browser.Selected?.Key) { next = row; break; }
        }
        if (next is null && now >= preloadCheckAfter)
        {
            for (int i = lastRow + 1; i <= preloadEnd; i++)
            {
                if (browser.Get(i) is not { Header: null, Map.BeatmapId: > 0, Map.BeatmapSetId: > 0 } row
                    || libraryVersions.TryGetValue(row.Key, out var check) && check.Expires > now) continue;
                next = row;
                preloadCheckAfter = now.AddSeconds(3);
                break;
            }
        }
        if (next is null) return;
        checkingRow = next;
        versionCancellation = new();
        var token = versionCancellation.Token;
        string workspace = LibrarySettings.Workspace;
        versionTask = Task.Run(() => client.CheckAsync(workspace, browser.ReadDifficulties(next, token), token), token);
    }

    private uint UpdateColour => LightEditorTheme ? 0x1661A8u : 0x85C9FFu;

    private void DrawVersionCount(ICanvas c, LibrarySetRow row, string count, float x, float y, float available)
    {
        if (versionBrowser == libraryBrowser && libraryVersions.TryGetValue(row.Key, out var check)
            && check.Available + check.Different > 0)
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
        c.Text(count, x, y, 11, Accent, available);
    }

    private VersionCheck? SelectedVersions => versionBrowser == libraryBrowser && libraryBrowser?.Selected is { } selected
        ? libraryVersions.GetValueOrDefault(selected.Key) : null;
    private bool ShowUpdateButton => SelectedVersions is { } status && status.Available + status.Different > 0;

    private void DrawUpdateButton(ICanvas c, float x, LibrarySetRow row)
    {
        if (SelectedVersions is not { } status || !ShowUpdateButton) return;
        var bounds = new Rect(x, 312, 288, 31);
        c.Fill(bounds, MixThemeColour(Surface, UpdateColour, .12f), 4);
        c.Stroke(bounds, UpdateColour, radius: 4);
        Button(c, bounds, L.Get("library.beatmap.review", status.Available + status.Different), () =>
        {
            if (DiscardConfirmationVisible || SynchronizationBusy || libraryBrowser?.Selected?.Key != row.Key || SelectedVersions != status) return;
            PauseVersionChecks();
            libraryClickedCard = null;
            updateChoices = status.Files.Where(v => v.CanUpdate).ToArray();
            updatePage = 0;
            checkedUpdates.Clear();
            foreach (var item in updateChoices)
                if (item.State == BeatmapVersionState.Available) checkedUpdates.Add(item);
            string workspace = LibrarySettings.Workspace;
            ShowDiscardConfirmation(answer =>
            {
                if (answer != 7 || checkedUpdates.Count == 0) { updateChoices = null; checkedUpdates.Clear(); return; }
                var selected = checkedUpdates.ToArray();
                Task? pending = versionTask;
                applyingUpdates = Task.Run(async () =>
                {
                    if (pending is not null) await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    await BeatmapUpdates!.ApplyAsync(workspace, selected, CancellationToken.None);
                });
            });
        }, enabled: !SynchronizationBusy);
    }

    private void PumpBeatmapUpdates()
    {
        if (applyingUpdates is not { IsCompleted: true } task) return;
        applyingUpdates = null; updateChoices = null;
        foreach (var item in checkedUpdates)
        {
            libraryPendingDirectories.Add(item.Source.Directory);
            if (WorkspaceSession?.Manifest.Difficulties.Any(d =>
                WorkspaceSynchronization.Paths.Equals(WorkspaceSynchronization.Target(d), item.Source.Path)) == true)
                deferUpdatedProjectSync = true;
        }
        libraryVersions.Clear();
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
        c.Text(L.Get(busy ? "library.beatmap.busy" : "library.beatmap.prompt"), x + 24, y + 20, 17, Foreground, inner, true);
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
