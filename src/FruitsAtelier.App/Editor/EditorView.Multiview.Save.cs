using FruitsAtelier.App.Platform;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record ExternalSave(LibraryMap Source, string Hash, MapDocument Snapshot);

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
        else if (state.Active.Session.History.IsDirty) SaveExternal(state);
    }

    private void SaveExternal(MultiviewState state, Action? saved = null, Action? cancelled = null)
    {
        var lane = state.External!;
        var source = lane.Source!;
        var hash = lane.SourceHash;
        var snapshot = lane.Map.DeepClone();
        string name = lane.Session.Name;
        var settings = LibrarySettings;
        string? local = WorkspaceSession?.Directory;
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
            return new ExternalSave(next, WorkspaceProject.Hash(path), snapshot);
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
        var lane = state.External!;
        int index = Array.FindIndex(lane.Alternatives, m => m.Path == lane.Source!.Path || m.Path == lane.Source.LinkedOsuPath);
        if (index >= 0) lane.Alternatives[index] = result.Source;
        lane.Source = result.Source;
        lane.SourceHash = result.Hash;
        lane.Session.History.MarkSaved(result.Snapshot);
        libraryProjectsNeedReindex = true;
        InvalidateLibraryRatings();
        SetNotice(L.Get("files.saved", result.Source.ProjectPath!));
        if (lane.Session.History.IsDirty) cancelled?.Invoke();
        else saved?.Invoke();
    }

    private bool ConfirmLaneChanges(MultiviewState state, Action proceed, Action? cancelled = null)
    {
        var lane = state.Active;
        if (!lane.Session.History.HasDocumentChanges) return false;
        if (DiscardConfirmationVisible || !MultiControlsAvailable || state.Saving is not null)
        {
            cancelled?.Invoke();
            return true;
        }
        state.ConfirmingChange = true;
        ShowDiscardConfirmation(answer =>
        {
            state.ConfirmingChange = false;
            if (answer == 6)
            {
                if (lane.Source is not null) SaveExternal(state, proceed, cancelled);
                else if (!BeginWorkspaceSave(saved =>
                {
                    if (saved && !lane.Session.History.IsDirty) proceed();
                    else cancelled?.Invoke();
                })) cancelled?.Invoke();
            }
            else if (answer == 7)
            {
                lane.Session.History.DiscardDocumentChanges();
                Select(Guid.Empty);
                proceed();
            }
            else cancelled?.Invoke();
        });
        return true;
    }

    public bool ResolveMultiviewBeforeLeaving(Action continuation, Action? cancelled = null)
        => multiview is { } state && EditingExternal && ConfirmLaneChanges(state, () =>
        {
            ExitMultiview();
            if (!MultiviewVisible) continuation();
            else cancelled?.Invoke();
        }, cancelled);
}
