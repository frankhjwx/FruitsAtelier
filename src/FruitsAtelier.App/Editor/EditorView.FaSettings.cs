using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    public bool CurrentDifficultyFaOnly => CurrentSession.FaOnly;
    private string faOnlyPromptPath = "";

    private void ShowAddDifficulty()
    {
        if (RejectPatternProjectOperation()) return;
        if (!PrepareFileOperation()) return;
        newDifficultyFaOnly = false;
        newDifficultyUseSource = LibrarySettings.NewDifficultyUseSource; newDifficultyTemplateTab = false;
        newDifficultySourcesOpen = false;
        newDifficultySource = activeDifficulty; newDifficultyTemplate = 0;
        newDifficultyName = L.Get("project.defaultDifficulty", difficulties.Count + 1);
        SelectInput("newDiff:0", newDifficultyName);
        ShowDiscardConfirmation(answer =>
        {
            if (answer != 6 || !CanCreateDifficulty || !AddDifficulty(faOnly: newDifficultyFaOnly,
                copyFrom: newDifficultyUseSource && !newDifficultyTemplateTab ? newDifficultySource : null,
                template: newDifficultyUseSource && newDifficultyTemplateTab ? LibrarySettings.MapTemplates[newDifficultyTemplate] : null,
                difficultyName: newDifficultyName)) return;
            if (!newDifficultyFaOnly && !string.IsNullOrWhiteSpace(LibrarySettings.Songs)) ShowWorkspaceExport();
        });
        addDifficultyConfirmation = true;
    }

    private void DrawFaSettings(ICanvas c, Rect bounds, bool live)
    {
        bool faOnly = live ? CurrentDifficultyFaOnly : songFaOnly;
        ToggleSwitch(c, new(bounds.X, bounds.Y, bounds.Width, 38), L.Get("song.syncToOsu"), !faOnly, () =>
        {
            if (EditingExternal) return;
            if (live) RequestDifficultyFaOnly(!CurrentDifficultyFaOnly);
            else songFaOnly = !songFaOnly;
        });
        var lines = WrapSyncText(c, L.Get(faOnly ? "song.faOnlyHelp" : "song.syncHelp"), bounds.Width);
        for (int i = 0; i < lines.Length; i++)
            c.Text(lines[i].Text, bounds.X, bounds.Y + 52 + i * 22, 13, Muted, bounds.Width);
        if (!AspireEnabled) return;
        float y = bounds.Y + 90 + lines.Length * 22;
        c.Text(L.Get("aspire.category"), bounds.X, y, 14, Accent, bounds.Width, true);
        var help = WrapSyncText(c, L.Get("aspire.enable"), Math.Max(40, bounds.Width - 64));
        for (int i = 0; i < help.Length; i++)
            c.Text(help[i].Text, bounds.X, y + 34 + i * 22, 12, Foreground, Math.Max(40, bounds.Width - 64));
        ToggleSwitch(c, new(bounds.Right - 58, y + 28, 58, 38), "",
            live ? Document.EnableSliderBpmMultiplier : songEnableSliderBpm, () =>
            {
                if (live) Edit(L.Get("aspire.enable"), () => Document.EnableSliderBpmMultiplier = !Document.EnableSliderBpmMultiplier);
                else songEnableSliderBpm = !songEnableSliderBpm;
            });
    }

    private void RequestDifficultyFaOnly(bool faOnly)
    {
        if (RejectPatternProjectOperation()) return;
        if (EditingExternal || faOnly == CurrentDifficultyFaOnly || NotifySynchronizationBlocked()) return;
        Guid id = difficulties[activeDifficulty].Id;
        var entry = WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(d => d.Id == id);
        string? source = entry is null ? null : WorkspaceSynchronization.Target(entry);
        if (faOnly && source is not null && File.Exists(source))
        {
            try
            {
                string expected = WorkspaceProject.Hash(source);
                ShowDiscardConfirmation(answer =>
                {
                    if (answer is 6 or 7) BeginDifficultyFaOnly(id, true, answer == 7, expected);
                    else songFaOnly = CurrentDifficultyFaOnly;
                });
                faOnlyPromptPath = source;
                faOnlyConfirmation = true;
            }
            catch (Exception error) { ShowError(error.Message); }
        }
        else BeginDifficultyFaOnly(id, faOnly, false, null);
    }

    private void MarkMissingDifficultyFaOnly(Guid id)
    {
        if (NotifySynchronizationBlocked() || !syncStatuses.TryGetValue(id, out var status) || status.State != WorkspaceSyncState.Missing
            || WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(d => d.Id == id) is not { } entry) return;
        if (!WorkspaceSynchronization.NeedsReferenceSearch(entry))
        {
            syncDifficulty = id;
            RefreshSynchronization(reviewResolved: true);
            return;
        }
        if (ExportVisible)
        {
            afterSynchronization = null;
            exportPage = saveProjectAfterExport = false;
        }
        BeginDifficultyFaOnly(id, true, false, null);
    }

    private void BeginDifficultyFaOnly(Guid id, bool faOnly, bool deleteOsu, string? expected)
    {
        if (WorkspaceSession is not { } original)
        {
            difficulties.Single(d => d.Id == id).FaOnly = faOnly;
            projectStructureDirty = true;
            return;
        }
        var project = CaptureProject();
        var session = DetachedSession(original, project);
        MarkPendingExports(session, difficulties.Where(DifficultyIsDirty).Select(d => d.Id).ToArray());
        syncDifficulty = id; syncPreserveHistory = true; syncCommitPreservesActiveDifficulty = true;
        syncPage = "applying";
        if (!faOnly && WorkspaceSynchronization.Target(session.Manifest.Difficulties.Single(d => d.Id == id)) is null)
            afterSynchronization = ShowWorkspaceExport;
        syncCommitTask = Task.Run(() => WorkspaceDifficultySettings.SetFaOnly(session, project, id, faOnly, deleteOsu, expected));
        hits.Clear(); fields.Clear();
    }

    private void DrawDifficultySettingsConfirmation(ICanvas c)
    {
        if (addDifficultyConfirmation) { DrawNewDifficulty(c); return; }
        float w = Math.Min(660, width - 32), h = 340;
        float x = (width - w) / 2, y = (height - h) / 2;
        c.Fill(new(0, 0, width, height), Background, opacity: .7f);
        c.Fill(new(x, y, w, h), Panel, 8); c.Stroke(new(x, y, w, h), Accent, 2, 8);
        c.Text(L.Get("song.faOnlyPrompt"), x + 22, y + 22, 18, Foreground, w - 44, true);
        var lines = WrapSyncText(c, L.Get("song.faOnlyDeleteHelp"), w - 44);
        for (int i = 0; i < lines.Length; i++) c.Text(lines[i].Text, x + 22, y + 60 + i * 22, 13, Muted, w - 44);
        c.Text(faOnlyPromptPath, x + 22, y + 136, 11, Muted, w - 44);
        Button(c, new(x + 22, y + h - 158, w - 44, 36), L.Get("song.faOnlyKeepFile"), () => AnswerDiscard(6), true);
        Button(c, new(x + 22, y + h - 112, w - 44, 36), L.Get("song.faOnlyDeleteFile"), () => AnswerDiscard(7));
        Button(c, new(x + 22, y + h - 66, w - 44, 36), L.Get("mac.cancel"), () => AnswerDiscard(2));
    }
}
