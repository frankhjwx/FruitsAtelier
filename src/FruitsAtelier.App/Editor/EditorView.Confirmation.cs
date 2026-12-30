using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private Action<int>? discardConfirmation;
    private bool deleteProjectConfirmation, replaceBackgroundConfirmation;
    private bool addDifficultyConfirmation, faOnlyConfirmation, newDifficultyFaOnly;
    private bool offerSongsExport;
    private bool libraryExitConfirmation;
    private bool keepDeletedProjectBackup;
    private bool ContentConfirmationVisible => MapTemplatesVisible || FazVisible || discardConfirmation is not null || pendingLanguage is not null || VersionHistoryVisible || SynchronizationVisible || previousSaveRestore is not null;
    public bool DiscardConfirmationVisible => ContentConfirmationVisible || SynchronizationBlocksInput || libraryRecycleTask is not null || applyingUpdates is not null;

    public void ShowDiscardConfirmation(Action<int> answer)
    {
        if (DiscardConfirmationVisible) return;
        offerSongsExport = false;
        previousSaveConfirmation = false;
        CancelInteraction(); menu = -1; contextItems.Clear();
        discardConfirmation = answer;
        hits.Clear(); fields.Clear();
    }

    private void ShowLibraryExitConfirmation()
    {
        ShowDiscardConfirmation(answer => { if (answer == 7) RequestClose?.Invoke(); });
        libraryExitConfirmation = true;
    }

    public void CancelLibraryExitConfirmation()
    {
        if (libraryExitConfirmation) AnswerDiscard(2);
    }

    public void ShowDeleteProjectConfirmation(Action<bool, bool> answer)
    {
        ShowDiscardConfirmation(value => answer(value == 7, keepDeletedProjectBackup));
        keepDeletedProjectBackup = false;
        deleteProjectConfirmation = true;
    }

    private void AnswerDiscard(int answer)
    {
        if (FazVisible) { CloseFaz(); return; }
        if (previousSaveRestore is not null) return;
        if (pendingLanguage is not null) { AnswerLanguageNotice(answer == 6); return; }
        if (SynchronizationBlocksInput) return;
        if (VersionHistoryVisible) { if (versionRestoreTask is null) CloseVersionHistory(); return; }
        if (SynchronizationVisible) { CancelSynchronization(); return; }
        var callback = discardConfirmation;
        discardConfirmation = null; hitsoundingPasteConfirmation = false;
        addDifficultyConfirmation = faOnlyConfirmation = false;
        deleteProjectConfirmation = false;
        libraryExitConfirmation = false;
        replaceBackgroundConfirmation = false;
        offerSongsExport = false;
        previousSaveConfirmation = false;
        hits.Clear();
        galleryDeletingFolder = null;
        callback?.Invoke(answer);
    }

    private void DrawDiscardConfirmation(ICanvas c)
    {
        if (MapTemplatesVisible) { DrawMapTemplates(c); return; }
        if (FazVisible) { DrawFaz(c); return; }
        if (LibraryOpening)
        {
            if (mediaPreparationInEditor || difficultyPauseTask is not null) { hits.Clear(); fields.Clear(); }
            else DrawSynchronizationWait(c);
            return;
        }
        if (SynchronizationWaitVisible) { DrawSynchronizationWait(c); return; }
        if (SynchronizationBlocksInput)
        {
            if (syncPage == "applying" && syncMerges.TryGetValue(syncDifficulty, out var merge)
                && merge.Conflicts.Count > 0 && syncComparisons.TryGetValue(syncDifficulty, out var comparison))
            {
                DrawSyncComparison(c, merge, comparison);
                c.Fill(new(0, 0, width, height), Background, opacity: .65f);
                c.Text(L.Get("sync.applying"), 36, height / 2, 20, Foreground, width - 72, true);
            }
            else DrawStatus(c);
            hits.Clear(); fields.Clear(); return;
        }
        if (VersionHistoryVisible) { DrawVersionHistory(c); return; }
        if (SynchronizationVisible) { DrawSynchronization(c); return; }
        if (!DiscardConfirmationVisible) return;
        hits.Clear(); fields.Clear();
        if (deletingLibrarySet is not null) { DrawLibrarySetDeletion(c); return; }
        if (updateChoices is not null) { DrawBeatmapUpdateConfirmation(c); return; }
        if (libraryExitConfirmation)
        {
            float left = (width - 500) / 2, top = (height - 180) / 2;
            c.Fill(new(0, 0, width, height), Background, opacity: .65f);
            c.Fill(new(left, top, 500, 180), Panel, 8);
            c.Stroke(new(left, top, 500, 180), Accent, 2, 8);
            c.Text(L.Get("ui.exitMenu"), left + 24, top + 24, 20, Foreground, 452, true);
            c.Text(L.Get("library.exitPrompt"), left + 24, top + 62, 14, Foreground, 452);
            Button(c, new(left + 24, top + 116, 210, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true);
            Button(c, new(left + 266, top + 116, 210, 40), L.Get("ui.exitMenu"), () => AnswerDiscard(7));
            return;
        }
        if (hitsoundingPasteConfirmation) { DrawHitsoundingPasteConfirmation(c); return; }
        if (SliderCanvasChoiceVisible) { DrawSliderCanvasChoice(c); return; }
        if (nativeDifficultyConflict is not null) { DrawNativeDifficultyConflict(c); return; }
        if (galleryDeletingFolder is not null) { DrawGalleryFolderDeletion(c); return; }
        if (pendingLanguage is not null) { DrawLanguageNotice(c); return; }
        if (previousSaveConfirmation || previousSaveRestore is not null)
        {
            float left = (width - 500) / 2, top = (height - 180) / 2;
            c.Fill(new(0, 0, width, height), Background, opacity: .65f);
            c.Fill(new(left, top, 500, 180), Panel, 8);
            c.Stroke(new(left, top, 500, 180), Accent, 2, 8);
            c.Text(L.Get("history.revertSave"), left + 24, top + 24, 20, Foreground, 452, true);
            c.Text(L.Get(previousSaveRestore is null ? "history.revertSavePrompt" : "history.restoring"), left + 24, top + 62, 14, Foreground, 452);
            Button(c, new(left + 24, top + 116, 210, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true, previousSaveRestore is null);
            Button(c, new(left + 266, top + 116, 210, 40), L.Get("history.revertSave"), () => AnswerDiscard(7), enabled: previousSaveRestore is null);
            return;
        }
        if (addDifficultyConfirmation || faOnlyConfirmation)
        {
            DrawDifficultySettingsConfirmation(c);
            return;
        }
        if (replaceBackgroundConfirmation)
        {
            float left = (width - 500) / 2, top = (height - 180) / 2;
            c.Fill(new(0, 0, width, height), Background, opacity: .65f);
            c.Fill(new(left, top, 500, 180), Panel, 8);
            c.Stroke(new(left, top, 500, 180), Accent, 2, 8);
            c.Text(L.Get("background.replacePrompt"), left + 24, top + 24, 18, Foreground, 452, true);
            c.Text(L.Get("background.keepOld"), left + 24, top + 66, 13, Muted, 452);
            Button(c, new(left + 24, top + 116, 210, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true);
            Button(c, new(left + 266, top + 116, 210, 40), L.Get("background.replace"), () => AnswerDiscard(7));
            return;
        }
        if (deleteProjectConfirmation)
        {
            float left = (width - 500) / 2, top = (height - 200) / 2;
            c.Fill(new(left, top, 500, 200), Panel, 8);
            c.Stroke(new(left, top, 500, 200), Accent, 2, 8);
            c.Text(L.Get("library.deleteProjectConfirm"), left + 24, top + 28, 20, Foreground, 452, true);
            c.Text(L.Get("library.deleteProjectHelp"), left + 24, top + 72, 13, Muted, 452);
            Button(c, new(left + 24, top + 100, 452, 30), (keepDeletedProjectBackup ? "☑ " : "☐ ") + L.Get("library.keepDeletedBackup"), () => keepDeletedProjectBackup = !keepDeletedProjectBackup, keepDeletedProjectBackup);
            Button(c, new(left + 24, top + 144, 210, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true);
            Button(c, new(left + 266, top + 144, 210, 40), L.Get("library.deleteProject"), () => AnswerDiscard(7));
            return;
        }
        if (offerSongsExport)
        {
            float left = (width - 600) / 2, top = (height - 210) / 2;
            c.Fill(new(left, top, 600, 210), Panel, 8);
            c.Stroke(new(left, top, 600, 210), Accent, 2, 8);
            c.Text(L.Get("library.savedWorkspaceTitle"), left + 24, top + 24, 20, Foreground, 552, true);
            c.Text(L.Get("library.offerSongsExport"), left + 24, top + 68, 14, Foreground, 552);
            c.Text(L.Get("library.offerSongsExportHelp"), left + 24, top + 94, 14, Muted, 552);
            Button(c, new(left + 24, top + 146, 264, 40), L.Get("library.workspaceOnly"), () => AnswerDiscard(2));
            Button(c, new(left + 312, top + 146, 264, 40), L.Get("library.exportToSongs"), () => AnswerDiscard(6), true);
            return;
        }
        float x = (width - 500) / 2, y = (height - 180) / 2;
        c.Fill(new(x, y, 500, 180), Panel, 8);
        c.Stroke(new(x, y, 500, 180), Accent, 2, 8);
        string target = multiview is { ConfirmingChange: true } state
            ? " · " + (state.Cross ? (EditingExternal ? "B · " : "A · ") : "") + state.Active.Session.Name : "";
        c.Text(L.Get("window.unsavedTitle") + target, x + 24, y + 24, 20, Foreground, 452, true);
        c.Text(L.Get(target.Length > 0 ? "multiview.savePrompt" : "window.unsavedPrompt"), x + 24, y + 62, 14, Foreground, 452);
        Button(c, new(x + 24, y + 116, 140, 40), L.Get("mac.save"), () => AnswerDiscard(6));
        Button(c, new(x + 180, y + 116, 140, 40), L.Get("mac.discard"), () => AnswerDiscard(7));
        Button(c, new(x + 336, y + 116, 140, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true);
    }
}
