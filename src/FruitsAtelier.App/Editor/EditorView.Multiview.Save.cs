using FruitsAtelier.App.Platform;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record ExternalSave(MultiLane Lane, LibraryMap Source, string Hash, MapDocument Snapshot,
        List<(MultiLane Lane, LibraryMap Source, string Hash)> Imported);

    private static bool MatchesSource(LibraryMap source, LibraryMap map) =>
        WorkspaceSynchronization.Paths.Equals(source.Path, map.Path) ||
        WorkspaceSynchronization.Paths.Equals(source.LinkedOsuPath ?? source.Path, map.LinkedOsuPath ?? map.Path);

    private static (LibraryMap Source, bool FaOnly) ResolveMultiSource(LibraryMap map, LibrarySettings settings)
    {
        string? project = map.ProjectPath ?? new LibraryDatabase(settings.Workspace, settings.Songs).ProjectForSource(map.Directory)
            ?? WorkspaceAssociations.FindProject(settings.Workspace, map.Path);
        if (project is null) return (map, false);
        bool workspaceFile = map.Path.EndsWith(".catchdiff", StringComparison.OrdinalIgnoreCase);
        var manifest = WorkspaceProject.ReadManifest(project, includeSync: false);
        var entry = manifest.Difficulties.SingleOrDefault(d => WorkspaceSynchronization.Paths.Equals(map.Path,
            workspaceFile ? Path.Combine(project, d.File) : WorkspaceSynchronization.Target(d)));
        if (entry is null) throw new InvalidDataException(L.Get("library.setChanged"));
        var source = map with
        {
            Path = Path.Combine(project, entry.File), ProjectPath = project,
            LinkedOsuPath = WorkspaceSynchronization.Target(entry)
        };
        return (source, entry.FaOnly);
    }

    private void SaveMultiview()
    {
        if (multiview is not { } state || !MultiControlsAvailable || state.PendingChange || DiscardConfirmationVisible) return;
        if (editField >= 0 && !CommitField()) return;
        if (!EditingExternal) BeginWorkspaceSave();
        else if (state.Active.Session.History.IsDirty) SaveExternal(state, state.Active);
    }

    private void SaveExternal(MultiviewState state, MultiLane lane, Action? saved = null, Action? cancelled = null)
    {
        var source = lane.Source!;
        var hash = lane.SourceHash;
        var snapshot = lane.Map.DeepClone();
        string name = lane.Session.Name;
        var settings = LibrarySettings;
        string? local = WorkspaceSession?.Directory;
        var siblings = state.Retained.Append(state.External!).Where(other => other != lane && other.Source!.ProjectPath is null
            && WorkspaceSynchronization.Paths.Equals(source.Directory, other.Source.Directory)).ToArray();
        state.Saved = saved;
        state.Cancelled = cancelled;
        state.Error = "";
        state.Saving = Task.Run(() =>
        {
            if (WorkspaceProject.Hash(source.Path) != hash) throw new IOException(L.Get("library.setChanged"));
            var workspace = LibraryOperations.Open(source, settings);
            if (WorkspaceSynchronization.Paths.Equals(workspace.Directory, local)
                || source.ProjectPath is null && !workspace.IsNewImport)
                throw new IOException(L.Get("library.setChanged"));
            var entry = workspace.Manifest.Difficulties.SingleOrDefault(d => WorkspaceSynchronization.Paths.Equals(
                source.ProjectPath is null ? WorkspaceSynchronization.Target(d) : Path.Combine(workspace.Directory, d.File), source.Path));
            if (entry is null) throw new IOException(L.Get("library.setChanged"));
            MarkPendingExports(workspace, [entry.Id]);
            var result = WorkspaceProject.SaveDifficulty(workspace, entry.Id, snapshot, name);
            string path = Path.Combine(result.Directory, result.Manifest.Difficulties.Single(d => d.Id == entry.Id).File);
            var next = source with { ProjectPath = result.Directory, Path = path, Difficulty = name,
                LinkedOsuPath = source.LinkedOsuPath ?? WorkspaceSynchronization.Target(entry) };
            // First save imports every difficulty in this set. Subsequent saves must validate the new workspace files.
            var imported = new List<(MultiLane, LibraryMap, string)>();
            if (workspace.IsNewImport)
                foreach (var other in siblings)
                {
                    var original = other.Source!;
                    var sibling = result.Manifest.Difficulties.SingleOrDefault(d =>
                        WorkspaceSynchronization.Paths.Equals(WorkspaceSynchronization.Target(d), original.Path));
                    if (sibling?.SourceHash != other.SourceHash) continue;
                    string file = Path.Combine(result.Directory, sibling.File);
                    imported.Add((other, original with { ProjectPath = result.Directory, Path = file,
                        LinkedOsuPath = original.Path }, WorkspaceProject.Hash(file)));
                }
            return new ExternalSave(lane, next, WorkspaceProject.Hash(path), snapshot, imported);
        });
    }

    private void PumpExternalSave(MultiviewState state)
    {
        if (state.Saving is not { IsCompleted: true } task) return;
        state.Saving = null;
        var saved = state.Saved;
        var cancelled = state.Cancelled;
        state.Saved = state.Cancelled = null;
        ExternalSave result;
        try { result = task.GetAwaiter().GetResult(); }
        catch (Exception error)
        {
            ShowError(L.Reformat(error.Message));
            cancelled?.Invoke();
            return;
        }
        var lane = result.Lane;
        foreach (var (other, source, hash) in result.Imported)
        {
            other.Source = source;
            other.SourceHash = hash;
        }
        int index = Array.FindIndex(lane.Alternatives, m => MatchesSource(lane.Source!, m));
        if (index >= 0) lane.Alternatives[index] = result.Source;
        lane.Source = result.Source;
        lane.SourceHash = result.Hash;
        lane.Session.History.MarkSaved(result.Snapshot);
        libraryProjectsNeedReindex = true;
        InvalidateLibraryRatings();
        SetNotice(L.Get("files.saved", result.Source.ProjectPath!));
        if (lane.Session.History.IsDirty) cancelled?.Invoke();
        else
        {
            if (state.Retained.Remove(lane)) RetireLane(lane);
            saved?.Invoke();
        }
    }

    private sealed class SaveChoice(DifficultySession session, MultiLane? external = null)
    {
        public readonly DifficultySession Session = session;
        public readonly MultiLane? External = external;
        public bool? Save;
    }

    private bool ConfirmMultiviewExit(MultiviewState state, Action proceed, Action? cancelled = null)
    {
        if (DiscardConfirmationVisible || !MultiControlsAvailable || state.PendingChange || state.Captured
            || !PrepareFileOperation(preserveMultiview: true))
        {
            cancelled?.Invoke();
            return true;
        }
        var choices = difficulties.Where(d => d.History.HasDocumentChanges).Select(d => new SaveChoice(d))
            .Concat(state.Retained.Append(state.External).OfType<MultiLane>()
                .Where(l => l.Session.History.HasDocumentChanges).Select(l => new SaveChoice(l.Session, l))).ToArray();
        if (choices.Length == 0) return false;
        state.Choices = choices;
        state.ChoiceOffset = 0;
        ShowDiscardConfirmation(answer =>
        {
            state.Choices = null;
            if (answer != 6) { cancelled?.Invoke(); return; }
            var saves = new Queue<SaveChoice>(choices.Where(c => c.Save == true));
            SaveNext();

            void SaveNext()
            {
                if (saves.TryDequeue(out var choice))
                {
                    if (choice.External is { } lane) SaveExternal(state, lane, SaveNext, cancelled);
                    else if (!BeginWorkspaceSave(choice.Session, saved =>
                    {
                        if (saved && !choice.Session.History.HasDocumentChanges) SaveNext();
                        else cancelled?.Invoke();
                    }, false)) cancelled?.Invoke();
                    return;
                }
                // Defer discards until every requested save has succeeded.
                foreach (var item in choices.Where(c => c.Save == false))
                {
                    item.Session.History.DiscardDocumentChanges();
                    if (item.Session == CurrentSession) Select(Guid.Empty);
                }
                proceed();
            }
        });
        return true;
    }

    private void DrawMultiviewExit(ICanvas c, MultiviewState state, SaveChoice[] choices)
    {
        int rows = Math.Min(choices.Length, Math.Max(1, (int)((height - 224) / 50)));
        bool paged = rows < choices.Length;
        state.ChoiceOffset = Math.Min(state.ChoiceOffset, choices.Length - rows);
        float w = Math.Min(700, width - 32), h = 164 + rows * 50 + (paged ? 38 : 0);
        float x = (width - w) / 2, y = (height - h) / 2;
        c.Fill(new(0, 0, width, height), Background, opacity: .65f);
        c.Fill(new(x, y, w, h), Panel, 8);
        c.Stroke(new(x, y, w, h), Accent, 2, 8);
        c.Text(L.Get("window.unsavedTitle"), x + 22, y + 17, 20, Foreground, w - 44, true);
        c.Text(L.Get("multiview.savePrompt"), x + 22, y + 53, 13, Muted, w - 44);
        for (int i = 0; i < rows; i++)
        {
            var choice = choices[state.ChoiceOffset + i];
            float top = y + 86 + 50 * i;
            c.Text(choice.Session.Name, x + 22, top, 14, Foreground, w - 330, true);
            c.Text(choice.External is { } lane ? MultiTitle(lane) : ProjectName, x + 22, top + 20, 11, Muted, w - 330);
            SyncReviewButton(c, new(x + w - 304, top, 134, 36), L.Get("mac.save"), () => choice.Save = true, choice.Save == true);
            SyncReviewButton(c, new(x + w - 162, top, 140, 36), L.Get("mac.discard"), () => choice.Save = false, choice.Save == false);
        }
        if (paged)
        {
            float top = y + h - 106;
            Button(c, new(x + 22, top, 42, 30), "◀", () => state.ChoiceOffset = Math.Max(0, state.ChoiceOffset - rows),
                enabled: state.ChoiceOffset > 0);
            c.Text($"{state.ChoiceOffset + 1} – {state.ChoiceOffset + rows} / {choices.Length}", x + 78, top + 6, 12, Muted, 160);
            Button(c, new(x + 240, top, 42, 30), "▶", () => state.ChoiceOffset = Math.Min(choices.Length - rows, state.ChoiceOffset + rows),
                enabled: state.ChoiceOffset + rows < choices.Length);
        }
        float bottom = y + h - 60, button = (w - 74) / 4;
        Rect ActionBounds(int index) => new(x + 22 + (button + 10) * index, bottom, button, 38);
        bool ready = choices.All(choice => choice.Save.HasValue);
        SyncReviewButton(c, ActionBounds(0), L.Get("library.apply"), () => AnswerDiscard(6), ready, ready);
        SyncReviewButton(c, ActionBounds(1), L.Get("multiview.saveAll"), () => ApplyAll(true));
        SyncReviewButton(c, ActionBounds(2), L.Get("multiview.discardAll"), () => ApplyAll(false));
        SyncReviewButton(c, ActionBounds(3), L.Get("mac.cancel"), () => AnswerDiscard(2));

        void ApplyAll(bool save)
        {
            foreach (var choice in choices) choice.Save = save;
            AnswerDiscard(6);
        }
    }

    public bool ResolveMultiviewBeforeLeaving(Action continuation, Action? cancelled = null)
        => multiview is { } state && workspaceSaveTask is null && ConfirmMultiviewExit(state, () =>
        {
            FinishMultiview(state, false);
            continuation();
        }, cancelled);

    // Workspace saves keep linked exports pending. Those files need no second decision on this exit.
    public bool NeedsExitConfirmation(bool leavingMultiview) => leavingMultiview ? HasUnsavedWorkspaceChanges : IsDirty;
}
