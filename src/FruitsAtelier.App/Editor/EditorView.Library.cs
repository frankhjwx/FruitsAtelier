using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    public LibrarySettings LibrarySettings { get; private set; } = new();
    public WorkspaceSession? WorkspaceSession { get; set; }
    public bool LibraryVisible { get; private set; }
    public bool ExportVisible => exportPage;
    public Action<bool>? RequestLibraryFolder { get; set; }
    public Action<bool>? RequestLibraryImport { get; set; }
    public Action<LibraryMap, bool>? RequestLibraryOpen { get; set; }
    public Action<LibraryMap>? RequestLibraryOszExport { get; set; }
    public Action<LibraryMap>? RequestLibraryDelete { get; set; }
    public Action? RequestOszExport { get; set; }
    public Action<string>? RequestOsuExport { get; set; }
    public Action<bool, string>? RequestWorkspaceExport { get; set; }
    private LibraryDatabase? libraryDatabase;
    private Task<(LibraryDatabase Database, LibraryScan Scan)>? scanTask;
    private Task<(LibraryDatabase Database, string Workspace, string Songs)>? libraryStartupTask;
    private readonly HashSet<string> libraryRatingsToRefresh = [];
    // Bump when conversion or difficulty calculation changes the rating semantics.
    private static readonly LibraryFileCache ratingCache = new("stars", "catch-stars-2");
    private bool libraryRescanRequested;
    private readonly HashSet<string> libraryPendingDirectories = new(WorkspaceSynchronization.Paths);
    private string indexedWorkspace = "", indexedSongs = "";
    private bool libraryProjectsNeedReindex;
    private LibraryScanProgress? libraryScanProgress;
    private Task<LibraryBrowser>? searchTask;
    private Task<(long Revision, Dictionary<string, double?> Ratings)>? ratingTask;
    private string searchTaskQuery = "", libraryQuery = "", libraryError = "", libraryNotice = "";
    private string runningSearchQuery = "";
    private string? runningSearchSelection;
    private float runningSearchScroll;
    private bool runningSearchMyMaps, runningSearchFavourites, libraryResultsReady;
    private int runningFavouriteRevision;
    private LibraryBrowser? libraryBrowser;
    private int LibrarySetCount => libraryBrowser?.Count ?? 0;
    public int LibraryCachedRows => libraryBrowser?.CachedRows ?? 0;
    public int LibrarySetTotal => libraryBrowser?.SetCount ?? 0;
    private readonly List<(Rect Bounds, LibraryMap Map)> libraryCards = [];
    private Dictionary<string, double?> libraryRatings = [];
    private long libraryRatingRevision;
    private int libraryRatingCompleted, libraryRatingTotal;
    private string? libraryRatingKey;
    private string? selectedLibraryGroup;
    private bool librarySettingsOpen, libraryMyMapsOnly, exportPage, resourcePage;
    private int libraryField = -1, libraryDiffScroll;
    private float libraryScroll;
    private string exportName = "";
    private int exportMode;
    private string draftWorkspace = "", draftOsuRoot = "", draftDefaultSkin = "";
    private DateTime searchAfter, nextResourceCheck;
    private IReadOnlyList<string> resourceErrors = [];

    public void InitializeLibrary(bool show, LibrarySettings? settings = null, bool forceFirstRunSetup = false,
        bool requireAcknowledgements = false, string? acknowledgementsPath = null)
    {
        try { LibrarySettings = settings ?? LibrarySettings.Load(); }
        catch (Exception e) { libraryError = e.Message; }
        RefreshSeasonalTheme();
        ConfigurePatternGallery(Path.Combine(LibrarySettings.Workspace, "Patterns"));
        RestoreMapEditingPreferences();
        RestoreDockLayouts();
        SetPlaybackSpeed(CatchModRules.ClockRate(LibrarySettings.TestplayMods));
        playbackLineFromBottom = LibrarySettings.PlaybackLineFromBottom;
        canvasZoom = LibrarySettings.CanvasZoom;
        canvasTimeZoom = LibrarySettings.CanvasTimeZoom;
        objectTimelineScale = LibrarySettings.ObjectTimelineScale;
        waveformSpanMs = LibrarySettings.WaveformSpanMs;
        ApplyAudioVolume();
        draftWorkspace = LibrarySettings.Workspace; draftOsuRoot = LibrarySettings.OsuRoot; draftDefaultSkin = LibrarySettings.DefaultSkin ?? "";
        LibraryVisible = show;
        librarySettingsOpen = false; updatesPage = false;
        if (requireAcknowledgements && BeginAcknowledgements(() => CompleteLibraryInitialization(settings, forceFirstRunSetup), acknowledgementsPath)) return;
        CompleteLibraryInitialization(settings, forceFirstRunSetup);
    }

    private void CompleteLibraryInitialization(LibrarySettings? settings, bool forceFirstRunSetup)
    {
        if (forceFirstRunSetup || settings is null && !LibrarySettings.FirstRunSetupCompleted)
        {
            BeginFirstRunSetup();
            return;
        }
        LoadLibraryMemory();
        LoadLibraryPreview();
        string workspace = LibrarySettings.Workspace, songs = LibrarySettings.Songs;
        libraryStartupTask = Task.Run(() => (new LibraryDatabase(workspace, songs), workspace, songs));
        EnableFileMonitoring();
        historyCompressionEnabled = true;
        StartHistoryCompression(Path.GetFullPath(LibrarySettings.Workspace));
    }
    public void SetLibraryFolder(bool workspace, string path)
    {
        if (workspace) draftWorkspace = path; else draftOsuRoot = path;
    }
    public void ShowLibrary() => ShowLibrary(MultiviewVisible);

    private void ShowLibrary(bool leavingMultiview)
    {
        if (ResolvePatternSessionsBeforeLeaving(ShowLibrary) || ResolveMultiviewBeforeLeaving(() => ShowLibrary(true))) return;
        if (libraryOpenTask is not null) return;
        bool previousExitPending = mediaExitPending;
        mediaExitPending = true;
        if (WaitForSynchronization(ready => { if (ready) ShowLibrary(leavingMultiview); })) return;
        if (DiscardConfirmationVisible || !PrepareFileOperation()) { mediaExitPending = previousExitPending; return; }
        if (HasEditorProject && NeedsExitConfirmation(leavingMultiview))
        {
            ShowDiscardConfirmation(answer =>
            {
                if (answer == 2) { mediaExitPending = false; return; }
                try
                {
                    if (answer == 7) LeaveEditor();
                    else if (answer == 6) BeginWorkspaceSave(saved => { if (saved) LeaveEditor(); else mediaExitPending = false; });
                }
                catch (Exception error) { mediaExitPending = false; ShowError(L.Reformat(error.Message)); }
            });
            return;
        }
        LeaveEditor();
    }
    private void LeaveEditor()
    {
        libraryClickedCard = null;
        if (AudioPlaying) RequestTogglePlayback?.Invoke();
        menu = -1; contextItems.Clear(); languageMenuOpen = false;
        if (WorkspaceSession is { } session)
        {
            string? source = session.Manifest.Difficulties.FirstOrDefault(d => d.Id == difficulties[activeDifficulty].Id)?.Source;
            if (source is null && !LibraryUsesProjects) SwitchLibraryCategory(true);
            string? current = LibraryUsesProjects ? session.Directory : source is null ? null : Path.GetDirectoryName(source);
            if (current is not null)
            {
                if (libraryQuery.Length > 0 && libraryBrowser?.Selected?.Key != current)
                { libraryQuery = ""; libraryResultsReady = false; }
                SelectLibraryGroup(current);
            }
        }
        if (HasEditorProject)
        {
            ResetHitsounds();
            LoadProject(BeatmapProject.FromDocuments([new MapDocument { IsDemo = false }]));
            HasEditorProject = false;
            CloseMapsetVerifier();
        }
        hits.Clear(); fields.Clear();
        revealLibrarySelection = true;
        LibraryVisible = true; exportPage = resourcePage = false; libraryField = -1;
        librarySettingsOpen = false; updatesPage = false;
        if (libraryDatabase is null && libraryStartupTask is null) StartLibraryScan();
        else
        {
            if (libraryProjectsNeedReindex) QueueLibrarySearch();
            PumpPendingLibraryScan();
        }
    }
    private bool saveProjectAfterExport;
    public void ShowWorkspaceExport() => ShowWorkspaceExport(false);
    private void ShowWorkspaceExport(bool saveProject)
    {
        if (RejectPatternProjectOperation()) return;
        if (!HasEditorProject || ExportVisible) return;
        if (CurrentDifficultyFaOnly) { SetNotice(L.Get("song.faOnlyExportHelp")); return; }
        if (!PrepareFileOperation()) return;
        saveProjectAfterExport = saveProject;
        if (AudioPlaying) RequestTogglePlayback?.Invoke();
        if (ExportOverwriteTarget is null && !string.IsNullOrWhiteSpace(LibrarySettings.Songs))
        {
            RequestWorkspaceExport?.Invoke(false, CurrentDifficultyName);
            return;
        }
        exportName = ExportOverwriteTarget is null ? CurrentDifficultyName : CurrentDifficultyName + " (FruitsAtelier)";
        exportMode = CurrentDifficultyHasExport && !string.IsNullOrWhiteSpace(LibrarySettings.Songs) && ExportOverwriteTarget is { } target
            && WorkspaceProject.Within(LibrarySettings.Songs, target) ? 1 : 0;
        exportPage = true; LibraryVisible = false; librarySettingsOpen = false; updatesPage = false; libraryField = -1;
        menu = -1; contextItems.Clear(); hits.Clear(); fields.Clear();
    }
    public void CloseLibrary()
    {
        libraryTransition = null;
        PauseVersionChecks();
        deferUpdatedProjectSync = false;
        saveProjectAfterExport = false;
        libraryBrowser?.SuspendRatings();
        CloseCollectionDialog();
        if (LibraryVisible && !exportPage) { RememberLibraryPosition(); SaveLibraryMemory(); }
        LibraryVisible = !HasEditorProject; exportPage = resourcePage = false; librarySettingsOpen = false; updatesPage = false;
        libraryField = -1; libraryPointerActive = false; contextItems.Clear(); languageMenuOpen = false;
        papaya?.Cancel();
        if (WorkspaceSession is not null && !syncBypass) ShowSyncProblem(activeDifficulty);
    }
    public bool TryResumeLibraryProject(LibraryMap map, bool selectDifficulty = false)
    {
        if (WorkspaceSession is not { } session || map.ProjectPath is null || session.Directory != map.ProjectPath) return false;
        CloseLibrary();
        if (selectDifficulty) SelectLibraryDifficulty(map.Path);
        RefreshSynchronization();
        return true;
    }
    public void CheckWorkspaceResources()
    {
        if (WorkspaceSession is null) resourceErrors = [];
        nextResourceCheck = DateTime.MinValue;
        PumpWorkspaceResources();
    }
    public bool SaveWorkspace()
    {
        if (RejectPatternProjectOperation()) return false;
        if (!PrepareFileOperation()) return false;
        var project = CaptureProject();
        var dirty = difficulties.Where(DifficultyIsDirty).Select(d => d.Id).ToArray();
        if (WorkspaceSession is null)
        {
            WorkspaceSession = WorkspaceProject.Create(LibrarySettings.Workspace, project, LibrarySettings.Songs);
            if (MarkPendingExports(WorkspaceSession, dirty)) WorkspaceProject.Save(WorkspaceSession, project, archiveBeforeSave: false);
        }
        else
        {
            MarkPendingExports(WorkspaceSession, dirty);
            WorkspaceProject.Save(WorkspaceSession, project);
            WorkspaceSession = WorkspaceSession with { Project = project };
        }
        RestorePendingExports(WorkspaceSession);
        MarkSaved(); CheckWorkspaceResources(); InvalidateLibraryRatings();
        libraryProjectsNeedReindex = true; QueueLibrarySearch();
        SetNotice(L.Get("files.saved", WorkspaceSession.Directory));
        return true;
    }
    private Task<WorkspaceSession>? workspaceSaveTask;
    private Action<bool>? workspaceSaveCompleted;
    private bool workspaceSaveBlocksInput;
    private Guid? workspaceSaveDifficulty;

    public bool BeginWorkspaceSave(Action<bool>? completed = null, bool songsExportOfferShown = false)
    {
        if (RejectPatternProjectOperation() || EditingExternal) return false;
        return BeginWorkspaceSave(multiview?.Active.Session, completed, songsExportOfferShown);
    }

    private bool BeginWorkspaceSave(DifficultySession? active, Action<bool>? completed, bool songsExportOfferShown)
    {
        if (!PrepareFileOperation(preserveMultiview: true)) return false;
        var single = active is not null && WorkspaceSession is { } existing && !projectStructureDirty
            && projectNotes == savedProjectNotes && ProjectName == existing.Project.Name
            && existing.Project.Difficulties.Any(d => d.Id == active.Id) ? active.Capture() : null;
        var project = single is not null ? WorkspaceSession!.Project : CaptureProject(active);
        var session = WorkspaceSession is { } current ? DetachedSession(current, project) : null;
        if (session is not null && songsExportOfferShown) session.Manifest.SongsExportOfferShown = true;
        string workspace = LibrarySettings.Workspace, songs = LibrarySettings.Songs;
        var dirty = difficulties.Where(d => (active is null || d == active) && DifficultyIsDirty(d)).Select(d => d.Id).ToArray();
        workspaceSaveDifficulty = active?.Id;
        workspaceSaveCompleted = completed;
        workspaceSaveBlocksInput = completed is not null;
        workspaceSaveTask = Task.Run(() =>
        {
            if (session is null)
            {
                session = WorkspaceProject.Create(workspace, project, songs, songsExportOfferShown);
                if (MarkPendingExports(session, dirty)) WorkspaceProject.Save(session, project, archiveBeforeSave: false);
            }
            else
            {
                MarkPendingExports(session, dirty);
                if (single is not null) return WorkspaceProject.SaveDifficulty(session, single.Id, single.Document, single.Name);
                WorkspaceProject.Save(session, project);
            }
            return session;
        });
        hits.Clear(); fields.Clear();
        return true;
    }

    private void PumpWorkspaceSave()
    {
        PumpDifficultySave();
        if (workspaceSaveTask is not { IsCompleted: true } task) return;
        workspaceSaveTask = null;
        var completed = workspaceSaveCompleted; workspaceSaveCompleted = null;
        var only = workspaceSaveDifficulty; workspaceSaveDifficulty = null;
        bool saved = false;
        try
        {
            WorkspaceSession = task.GetAwaiter().GetResult();
            RestorePendingExports(WorkspaceSession);
            savedProjectNotes = WorkspaceSession.Project.Notes;
            foreach (var diff in WorkspaceSession.Project.Difficulties)
                if (only is null || diff.Id == only)
                    difficulties.FirstOrDefault(d => d.Id == diff.Id)?.History.MarkSaved(diff.Document);
            if (ResourceSnapshotMatches(WorkspaceSession.Project)) projectStructureDirty = false;
            CheckWorkspaceResources(); InvalidateLibraryRatings(); libraryProjectsNeedReindex = true; QueueLibrarySearch();
            SetNotice(L.Get("files.saved", WorkspaceSession.Directory));
            saved = true;
        }
        catch (Exception error) { ShowError(L.Reformat(error.Message)); }
        completed?.Invoke(saved);
    }
    public bool CurrentDifficultyHasExport => WorkspaceSession?.Manifest.Difficulties
        .Any(d => d.Id == difficulties[activeDifficulty].Id && d.ExportConfirmed && d.ExportTarget is not null && d.ExportHash is not null) == true;
    public bool ProjectInSongs => !string.IsNullOrWhiteSpace(LibrarySettings.Songs) && (WorkspaceSession is { } session
        ? WorkspaceProject.HasExistingSongsFile(session.Manifest, LibrarySettings.Songs)
        : Document.SourcePath is { } path && WorkspaceProject.Within(LibrarySettings.Songs, path) && File.Exists(path));
    public void SaveProject()
    {
        if (MultiviewVisible) { SaveMultiview(); return; }
        if (PatternEditingActive) { SavePatternEditing(); return; }
        if (difficultySaveTask is not null || workspaceSaveTask is not null || syncCommitTask is not null) return;
        if (DiscardConfirmationVisible || ExportVisible || !PrepareFileOperation()) return;
        var entry = WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(d => d.Id == difficulties[activeDifficulty].Id);
        if (CurrentDifficultyFaOnly)
        {
            if (!BeginProjectSave()) BeginWorkspaceSave(saved => { if (saved && pendingExports.Count > 0) SaveProject(); });
            return;
        }
        bool importedDifficulty = entry?.Source is not null || Document.SourcePath is { } source && Path.GetExtension(source).Equals(".osu", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(LibrarySettings.Songs) && ProjectInSongs && entry?.ExportConfirmed != true && importedDifficulty)
        {
            ShowWorkspaceExport(saveProject: true);
            return;
        }
        if (BeginProjectSave()) return;
        if (WorkspaceSession is not null && (projectStructureDirty || projectNotes != savedProjectNotes || ProjectName != WorkspaceSession.Project.Name))
        {
            BeginWorkspaceSave(saved => { if (saved) SaveProject(); });
            return;
        }
        if (WorkspaceSession is { } syncSession && syncSession.Manifest.Difficulties.Any(d => WorkspaceSynchronization.Target(d) is not null) && !syncBypass)
        {
            syncDifficulty = difficulties[activeDifficulty].Id;
            RefreshSynchronization(SaveProject);
            return;
        }
        if (string.IsNullOrWhiteSpace(LibrarySettings.Songs)) { BeginWorkspaceSave(); return; }
        if (!ProjectInSongs)
        {
            if (WorkspaceSession?.Manifest.SongsExportOfferShown == true) { BeginWorkspaceSave(); return; }
            BeginWorkspaceSave(saved =>
            {
                if (!saved) return;
                ShowDiscardConfirmation(answer => { if (answer == 6) ShowWorkspaceExport(saveProject: true); });
                offerSongsExport = true;
            }, songsExportOfferShown: true);
            return;
        }
        if (CurrentDifficultyHasExport)
            RequestWorkspaceExport?.Invoke(true, CurrentDifficultyName);
        else if (importedDifficulty) ShowWorkspaceExport(saveProject: true);
        else BeginWorkspaceSave();
    }
    public void LoadWorkspace(WorkspaceSession session, bool checkAdditionalDifficulties = false, Guid? initialDifficultyId = null)
    {
        LoadProject(session.Project, initialDifficultyId); WorkspaceSession = session; CheckWorkspaceResources();
        RestorePendingExports(session);
        CheckTimingAlignmentOnOpen();
        libraryProjectsNeedReindex = true; QueueLibrarySearch(); CloseLibrary();
        if (session.Project.Difficulties.Any(d => d.Document.SliderImportState == SliderImportState.Pending)) PrepareImportedSliders(true);
        else if (checkAdditionalDifficulties) RefreshSynchronization();
        nextSyncCheck = DateTime.UtcNow + SyncCheckInterval;
    }
    public void LibraryExportFinished(WorkspaceExportPlan plan)
    {
        bool continueSave = saveProjectAfterExport;
        if (WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(d => d.Id == plan.DifficultyId) is { PendingExport: false })
            pendingExports.Remove(plan.DifficultyId);
        if (plan.ExpectedHash is null && WorkspaceSession is { } session)
        {
            LoadWorkspace(WorkspaceProject.Open(session.Directory));
            int index = WorkspaceSession!.Manifest.Difficulties.FindIndex(d => string.Equals(d.Source, plan.Target, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) SwitchDifficulty(index);
        }
        if (plan.PreviousTarget is not null && difficulties.FirstOrDefault(d => d.Id == plan.DifficultyId) is { } difficulty)
        {
            difficulty.History.RebaseSharedMetadata(document => document.SourcePath = plan.Target);
            difficulty.History.MarkSaved();
        }
        CheckWorkspaceResources();
        libraryPendingDirectories.Add(Path.GetDirectoryName(plan.Target)!);
        libraryProjectsNeedReindex = true; QueueLibrarySearch(); CloseLibrary();
        if (continueSave) SaveProject();
    }
    public void RefreshLibrary() { librarySettingsOpen = false; updatesPage = false; libraryRescanRequested = scanTask is { IsCompleted: false }; StartLibraryScan(); }
    private LibraryDatabase? scanningDatabase;
    private DateTime nextScanRefresh;
    private long searchedLibraryRevision = -1;
    private void PumpPendingLibraryScan()
    {
        if (!LibraryVisible || scanTask is not null || libraryStartupTask is not null) return;
        if (libraryRescanRequested) StartLibraryScan();
        else if (libraryPendingDirectories.Count > 0) StartLibraryScan(libraryPendingDirectories.ToArray());
    }
    private void StartLibraryScan(string[]? directories = null)
    {
        if (libraryStartupTask is not null) { libraryRescanRequested = true; return; }
        if (scanTask is not null)
        {
            if (directories is null) libraryRescanRequested = true;
            else libraryPendingDirectories.UnionWith(directories);
            return;
        }
        try
        {
            libraryRescanRequested = false;
            libraryPendingDirectories.Clear();
            string workspace = LibrarySettings.Workspace, songs = LibrarySettings.Songs;
            bool scanStandardMaps = LibrarySettings.ScanStandardMaps;
            string? priorityDirectory = libraryBrowser?.Selected?.Map.Directory ?? selectedLibraryGroup;
            var existing = indexedWorkspace == workspace && indexedSongs == songs ? libraryDatabase : null;
            Volatile.Write(ref scanningDatabase, null);
            searchedLibraryRevision = -1;
            Volatile.Write(ref libraryScanProgress, new(0, 0, 0));
            // Synchronous directory and SQLite work should leave pool workers free for the visible cards.
            scanTask = Task.Factory.StartNew(() =>
            {
                Platform.FazArchive.Recover(new LibrarySettings { Workspace = workspace, Songs = songs });
                var db = existing ?? new LibraryDatabase(workspace, songs);
                Volatile.Write(ref scanningDatabase, db);
                return (db, db.ScanDirectories(directories, progress: p => Volatile.Write(ref libraryScanProgress, p), scanStandardMaps: scanStandardMaps, priorityDirectory: priorityDirectory));
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            indexedWorkspace = workspace; indexedSongs = songs;
            libraryNotice = L.Get("library.scanning");
            libraryError = "";
            if (libraryBrowser is null) QueueLibrarySearch();
        }
        catch (Exception e) { libraryError = e.Message; }
    }
    private void QueueLibrarySearch() { searchAfter = DateTime.UtcNow.AddMilliseconds(25); searchTaskQuery = "\0"; }
    private void InvalidateLibraryRatings() { libraryRatingRevision++; libraryRatings.Clear(); libraryRatingsToRefresh.Clear(); }
    private void PumpLibrary()
    {
        PumpBeatmapUpdates();
        PumpLibrarySetDeletion();
        if (libraryStartupTask is { IsCompleted: true } startup)
        {
            libraryStartupTask = null;
            try
            {
                var initial = startup.GetAwaiter().GetResult();
                if (initial.Workspace != LibrarySettings.Workspace || initial.Songs != LibrarySettings.Songs)
                { StartLibraryScan(); return; }
                libraryDatabase = initial.Database;
                indexedWorkspace = initial.Workspace; indexedSongs = initial.Songs;
                QueueLibrarySearch();
                StartLibraryScan();
            }
            catch (Exception e) { libraryTransition = null; libraryError = e.Message; }
        }
        PumpStorage();
        PumpOsuCollections();
        PumpCollaboration();
        PumpVersionHistory();
        PumpFileMonitoring();
        PumpSynchronization();
        libraryBrowser?.Pump();
        if (libraryBrowser?.Error is { } browserError) libraryError = browserError;
        if (libraryMemoryDirty && DateTime.UtcNow >= libraryMemorySaveAfter) SaveLibraryMemory();
        if (scanTask is { IsCompleted: false } && Volatile.Read(ref scanningDatabase) is { } scanning && DateTime.UtcNow >= nextScanRefresh && scanning.Revision != searchedLibraryRevision)
        {
            libraryDatabase = scanning;
            searchedLibraryRevision = scanning.Revision;
            searchTaskQuery = "\0";
            nextScanRefresh = DateTime.UtcNow.AddSeconds(5);
        }
        if (scanTask is { IsCompleted: false } && Volatile.Read(ref libraryScanProgress) is { } progress)
            libraryNotice = L.Get("library.scanProgress", progress.Files, progress.Indexed, progress.Errors);
        if (scanTask is { IsCompleted: true })
        {
            try { var (db, result) = scanTask.GetAwaiter().GetResult(); libraryDatabase = db; libraryNotice = L.Get("library.indexed", result.Count); libraryError = ""; libraryRatingRevision++; libraryRatingsToRefresh.UnionWith(libraryRatings.Keys); QueueLibrarySearch(); }
            catch (Exception e) { libraryError = e.Message; QueueLibrarySearch(); }
            scanTask = null;
            PumpPendingLibraryScan();
        }
        if (!libraryPointerActive && searchTask is { IsCompleted: true })
        {
            try
            {
                var result = searchTask.GetAwaiter().GetResult();
                if (runningOrganizationKey != LibrarySearchKey || runningSearchQuery != libraryQuery || runningSearchMyMaps != libraryMyMapsOnly || runningSearchFavourites != libraryFavouritesOnly
                    || runningFavouriteRevision != libraryFavouriteRevision
                    || runningSearchSelection != selectedLibraryGroup)
                { result.Retire(); searchTask = null; searchTaskQuery = "\0"; return; }
                float fraction = libraryScroll - (int)libraryScroll;
                result.RetainDetails(libraryBrowser);
                libraryBrowser?.Retire(); libraryBrowser = result;
                libraryTransition = null;
                libraryBrowserQuery = runningSearchQuery;
                // A scroll during a refresh changes the viewport, not the query. Keep the new position and page it in.
                if (result.TopIndex >= 0 && runningSearchScroll == libraryScroll) libraryScroll = result.OffsetOf(result.TopIndex) + fraction;
                if (selectedLibraryGroup is null || scanTask is not { IsCompleted: false }) selectedLibraryGroup = result.Selected?.Key;
                libraryResultsReady = true;
                if (libraryResultsReady) RememberLibraryPosition();
            }
            catch (Exception e) { libraryTransition = null; libraryError = e.Message; }
            searchTask = null;
        }
        if (searchTask is null && libraryDatabase is not null && DateTime.UtcNow >= searchAfter && searchTaskQuery != LibrarySearchKey)
        {
            var db = libraryDatabase; string query = libraryQuery;
            runningSearchQuery = query; runningSearchMyMaps = libraryMyMapsOnly;
            runningSearchFavourites = libraryFavouritesOnly; runningFavouriteRevision = libraryFavouriteRevision;
            var favourites = LibraryFilterKeys;
            var organization = CurrentLibraryOrganization;
            runningOrganizationKey = LibrarySearchKey;
            searchTaskQuery = LibrarySearchKey;
            bool reindex = libraryProjectsNeedReindex;
            libraryProjectsNeedReindex = false;
            string? selected = selectedLibraryGroup, top = libraryResultsReady ? libraryBrowser?.Get(libraryBrowser.IndexAtOffset(libraryScroll))?.Key : null;
            float offset = libraryScroll;
            runningSearchSelection = selected; runningSearchScroll = libraryScroll;
            if (!reindex && libraryBrowser is { } reusable && reusable.CanReorder(db, query, false, favourites, organization))
                searchTask = reusable.Reorder(organization, selected, top, offset);
            else searchTask = Task.Run(() =>
            {
                if (reindex) db.ReindexProjects();
                return LibraryBrowser.Create(db, query, false, selected, top, offset, favourites, organization);
            });
        }
        if (ratingTask is { IsCompleted: true })
        {
            if (ratingTask.IsCompletedSuccessfully && ratingTask.Result.Revision == libraryRatingRevision)
                foreach (var (path, stars) in ratingTask.Result.Ratings)
                {
                    if (libraryRatings.Count >= 512) { string oldest = libraryRatings.Keys.First(); libraryRatings.Remove(oldest); libraryRatingsToRefresh.Remove(oldest); }
                    libraryRatings[path] = stars; libraryRatingsToRefresh.Remove(path);
                }
            ratingTask = null;
        }
        if (!librarySettingsOpen && !exportPage) PumpPendingLibraryScan();
        SaveLibraryPreview();
        PumpWorkspaceResources();
    }
    private void OpenLibraryCard(float x, float y)
    {
        if (librarySettingsOpen || exportPage || resourcePage || collectionDialogOpen || libraryWebButtons.Any(b => b.Bounds.Contains(x, y))) return;
        // A completed background reorder can move cards between the two clicks.
        if (libraryClickedCard is { } clicked && clicked.Bounds.Contains(x, y))
        {
            libraryClickedCard = null;
            OpenSelectedLibraryMap(clicked.Map);
            return;
        }
        foreach (var card in libraryCards)
        {
            if (!card.Bounds.Contains(x, y)) continue;
            OpenSelectedLibraryMap(card.Map);
            return;
        }
    }
    private void DrawLibrary(ICanvas c)
    {
        libraryCards.Clear(); libraryHeaders.Clear(); libraryWebButtons.Clear(); visibleUpdateRows.Clear(); localUpdateRows.Clear();
        libraryScrollTrack = libraryDiffTrack = default;
        libraryMapperSetupBounds = default;
        c.Fill(new(0, 0, width, height), Background);
        DrawHeader(c);
        c.Text(L.Get(resourcePage ? "library.referenceErrors" : exportPage ? "library.export" : "library.title"), 109, 11, 13, Foreground, width - 535, true);
        Button(c, new(HeaderNavigationBounds.X - 116, 6, 110, 28), L.Get("library.settings"), OpenSettings);
        Button(c, new(HeaderNavigationBounds.X - 262, 6, 140, 28), L.Get("difficulty.templateTab"), OpenMapTemplates);
        if (HasEditorProject) Button(c, HeaderNavigationBounds, L.Get("library.editor"), CloseLibrary);
        if (updatesPage) { DrawUpdates(c); return; }
        if (resourcePage)
        {
            c.Text(L.Get("library.referenceHelp"), 32, 96, 14, Muted, width - 64);
            DrawResourceErrors(c); return;
        }
        c.Fill(new(0, HeaderHeight, 190, height - HeaderHeight), Panel);
        Button(c, new(16, 88, 158, 36), L.Get("library.all"), () => SwitchLibraryCategory(false), !LibraryUsesProjects && libraryCollection is null);
        Button(c, new(16, 134, 158, 36), L.Get("library.myMaps"), () => SwitchLibraryCategory(true), libraryMyMapsOnly && !libraryFavouritesOnly);
        Button(c, new(16, 180, 158, 36), L.Get("library.favourites"), () => SwitchLibraryCategory(false, true), libraryFavouritesOnly);
        string notice = libraryNotice;
        if (scanTask is not null || libraryStartupTask is not null)
        {
            notice = L.Get("library.scanning");
            if (scanTask is not null && Volatile.Read(ref libraryScanProgress) is { } progress)
                notice += "\n" + L.Get("library.scanProgress", progress.Files, progress.Indexed, progress.Errors);
        }
        var ratingProgress = libraryBrowser?.RatingProgress;
        if (ratingProgress is null && ratingTask is not null && libraryRatingKey == libraryBrowser?.Selected?.Key)
            ratingProgress = (Volatile.Read(ref libraryRatingCompleted), libraryRatingTotal);
        if (ratingProgress is { } stars)
            notice += (notice.Length > 0 ? "\n" : "") + L.Get("library.ratingProgress", stars.Completed, stars.Total);
        if (ActiveBeatmapUpdates is not null && DateTime.UtcNow < updateNoticeUntil)
            notice = L.Get("library.beatmap.done", updatedFileCount) + "\n" + notice;
        if (ActiveBeatmapUpdates?.Pause is { } pause)
            notice = L.Get("library.beatmap.paused", pause.Status, pause.Seconds) + "\n" + notice;
        var noticeLines = notice.Split('\n');
        float noticeY = height - Math.Max(96, noticeLines.Length * 19 + 48);
        DrawLibraryCollections(c, Math.Min(height - 155, noticeY - 40));
        for (int i = 0; i < noticeLines.Length; i++) c.Text(noticeLines[i], 16, noticeY + i * 19, 12, Muted, 158);
        if (SkinName is { } skinName) c.Text(L.Get("skin.selector", skinName), 16, noticeY - 30, 12, Muted, 158);
        float listWidth = width - 558;
        var queryRect = new Rect(214, 84, width - 238, 40);
        c.Fill(queryRect, Surface, 6); c.Stroke(queryRect, libraryField == 2 ? Accent : Grid, radius: 6);
        DrawInputText(c, new(226, 95, queryRect.Width - 24, 20), libraryQuery, 14, libraryField == 2, "library:2");
        if (libraryQuery.Length == 0 && libraryField != 2)
            c.Text(L.Get("library.search"), 226, 95, 14, Muted, queryRect.Width - 24);
        hits.Add(new(queryRect, () => { libraryField = 2; FocusInput("library:2", libraryQuery, mouseX); }, true));
        bool initialLoading = libraryBrowser is null && (!libraryResultsReady || LibraryLoading);
        DrawLibraryOrganization(c, listWidth, initialLoading);
        if (revealLibrarySelection && LibrarySetCount > 0)
        {
            int selected = libraryBrowser?.Selected is { } selectedRow && selectedRow.Key == selectedLibraryGroup ? selectedRow.Index : -1;
            if (selected >= 0)
            {
                float selectedOffset = libraryBrowser!.OffsetOf(selected);
                if (selectedOffset < libraryScroll) libraryScroll = selectedOffset;
                else if (selectedOffset + 1 > libraryScroll + LibraryVisibleRows) libraryScroll = selectedOffset + 1 - LibraryVisibleRows;
                revealLibrarySelection = false;
            }
        }
        if (libraryResultsReady) libraryScroll = Math.Clamp(libraryScroll, 0, LibraryMaxScroll);
        // Keep the last populated viewport read-only until an uncached tab publishes its first page.
        var display = DisplayedLibrary;
        var previous = libraryTransition?.Position;
        float scroll = previous?.Scroll ?? libraryScroll;
        int firstRow = display?.IndexAtOffset(scroll) ?? 0;
        int lastRow = display?.IndexAtOffset(scroll + LibraryVisibleRows) ?? 0;
        int displayedCount = display?.Count ?? 0;
        int preloadEnd = Math.Min(displayedCount - 1, lastRow + 2);
        libraryBrowser?.RequestVisible(firstRow, lastRow);
        c.Clip(libraryListBounds);
        for (int i = firstRow; i < Math.Min(displayedCount, lastRow + 1); i++)
        {
            float y = libraryListBounds.Y + (display!.OffsetOf(i) - scroll) * 86;
            var rect = new Rect(214, y, listWidth, 78);
            var group = display.Get(i);
            if (group is null)
            {
                c.Fill(rect, Surface, 6);
                DrawLibrarySpinner(c, rect.X + 22, y + 39, Muted);
                c.Text(L.Get("browser.loading"), rect.X + 38, y + 30, 13, Muted, listWidth - 50);
                continue;
            }
            if (group.Header is { } header)
            {
                rect = new(214, y, listWidth, 26);
                c.Fill(rect, Panel, 4);
                c.Text((previous?.Expanded ?? libraryExpanded).Contains(header) ? "▾" : "▸", 226, y + 5, 13, Accent, 24);
                c.Text(L.Get("library.groupCount", LibraryGroupLabel(header), group.Count), 256, y + 5, 13, Foreground, listWidth - 58, true);
                libraryHeaders.Add((new(rect.X, Math.Max(rect.Y, libraryListBounds.Y), rect.Width,
                    Math.Max(0, Math.Min(rect.Bottom, libraryListBounds.Bottom) - Math.Max(rect.Y, libraryListBounds.Y))), header));
                continue;
            }
            var map = group.Map;
            if (previous is null && ActiveBeatmapUpdates is not null && rect.Bottom > libraryListBounds.Y
                && rect.Y < libraryListBounds.Bottom && HasOnlineDifficulties(group)) visibleUpdateRows.Add(group);
            libraryCards.Add((new(rect.X, Math.Max(rect.Y, libraryListBounds.Y), rect.Width,
                Math.Max(0, Math.Min(rect.Bottom, libraryListBounds.Bottom) - Math.Max(rect.Y, libraryListBounds.Y))), map));
            bool outsideSongs = group.InSongs == false;
            bool selected = (previous is null ? selectedLibraryGroup : previous.Selected) == group.Key;
            uint cardColour = outsideSongs ? Chrome(0x303449, MixThemeColour(Surface, Purple, .10f)) : selected ? Chrome(0x304445, SelectedSurface) : Surface;
            c.Fill(rect, cardColour, 6);
            if (outsideSongs && selected) c.Stroke(rect, Accent, 2, 6);
            c.Clip(rect);
            if (map.Background.Length > 0) c.Thumbnail(map.Background, new(224, y + 9, 76, 60));
            if (IsLibraryFavourite(map))
            {
                c.Image(Path.Combine(AppContext.BaseDirectory, "assets", "icons", "library", "favourite-star.png"), new(219.6f, y + 4.6f, 16, 16));
            }
            float webWidth = DrawLibraryWebButton(c, rect, map);
            string title = DisplayMetadata(map.Title, map.TitleUnicode);
            c.Text(title, 314, y + 10, 16, Foreground, listWidth - 116 - webWidth, true);
            string artist = DisplayMetadata(map.Artist, map.ArtistUnicode);
            c.Text(map.Creator.Length > 0 ? L.Get("library.artistMapper", artist, map.Creator) : artist, 314, y + 33, 12, Muted, listWidth - 116);
            float countWidth = listWidth - 116;
            if (outsideSongs)
            {
                string presence = L.Get("library.notInSongs");
                float badgeWidth = c.MeasureText(presence, 11) + 16;
                var badge = new Rect(rect.Right - badgeWidth - 12, y + 49, badgeWidth, 22);
                c.Fill(badge, Chrome(0x41465F, MixThemeColour(Surface, Purple, .15f)), 4);
                c.Text(presence, badge.X + 8, y + 53, 11, Foreground, badgeWidth - 16);
                countWidth = Math.Max(0, badge.X - 324);
            }
            bool workspaceListing = (libraryTransition?.ProjectLabels ?? (libraryMyMapsOnly || libraryFavouritesOnly)) && map.ProjectPath is not null;
            string countLabel = workspaceListing && group.MissingCount > 0
                ? L.Get("library.projectMissingCount", group.Count - group.MissingCount, group.MissingCount)
                : L.Get(workspaceListing ? "library.projectCount" : "library.diffCount", group.Count);
            DrawVersionCount(c, group, countLabel, 314, y + 53, countWidth);
            c.Unclip();
        }
        c.Unclip();
        DrawLibraryScrollbar(c, new(libraryListBounds.Right + 6, libraryListBounds.Y, 10, libraryListBounds.Height), scroll, display?.Extent ?? 0, LibraryVisibleRows, false);
        if (libraryTransition is null) CheckVisibleVersions(lastRow, preloadEnd);
        int detailHits = hits.Count;
        if (display is not null) DrawLibraryDetails(c, width - 320, display);
        if (libraryTransition is not null)
        {
            hits.RemoveRange(detailHits, hits.Count - detailHits);
            libraryCards.Clear(); libraryHeaders.Clear(); libraryWebButtons.Clear();
            libraryScrollTrack = libraryDiffTrack = default;
        }
        else if (libraryMyMapsOnly && !(LibrarySettings.MapperUsernames?.Any(name => !string.IsNullOrWhiteSpace(name)) ?? false))
        {
            c.Text(L.Get("library.myMapsSetup"), 226, 204, 15, Muted, listWidth - 24);
            libraryMapperSetupBounds = new(226, 242, Math.Min(240, listWidth - 24), 32);
            c.Fill(libraryMapperSetupBounds, Surface, 4);
            c.Stroke(libraryMapperSetupBounds, Grid, radius: 4);
            Button(c, libraryMapperSetupBounds, L.Get("library.settings"), OpenSettings);
        }
        else if (LibrarySetCount == 0) c.Text(initialLoading ? L.Get("library.scanning") : L.Get(string.IsNullOrWhiteSpace(LibrarySettings.Songs) && !LibraryUsesProjects ? "library.unboundEmpty" : "library.empty"), 226, 204, 15, Muted, listWidth - 24);
        if (libraryError.Length > 0) c.Text(libraryError.Replace('\n', ' '), 214, height - 34, 12, Error, width - 238);
        else c.Text(L.Get("library.dropHint"), 214, height - 34, 12, Muted, width - 238);
    }
    private void DrawLibraryDetails(ICanvas c, float x, LibraryBrowser display)
    {
        var group = display.Selected;
        if (group is null || group.Header is not null) return;
        var map = group.Map;
        c.Text(DisplayMetadata(map.Title, map.TitleUnicode), x, 170, 15, Foreground, 288, true);
        c.Text(DisplayMetadata(map.Artist, map.ArtistUnicode) + " · " + map.Creator, x, 201, 12, Muted, 288);
        c.Text(map.Tags, x, 228, 12, Muted, 288);
        c.Text(map.Directory, x, 250, 11, Muted, 288);
        LibraryActionButton(c, new(x, 272, ActiveBeatmapUpdates is null ? 288 : 154, 38),
            L.Get(map.ProjectPath is null ? "library.start" : "library.continue"), () => OpenSelectedLibraryMap(map));
        if (ActiveBeatmapUpdates is not null) DrawCheckButton(c, x + 162, group);
        DrawUpdateButton(c, x, group);
        float firstY = ShowUpdateButton ? 368 : 334;
        int count = LibraryVisibleDifficulties;
        int start = Math.Clamp(libraryTransition?.Position.DifficultyScroll ?? libraryDiffScroll, 0, Math.Max(0, group.Count - count));
        if (libraryTransition is null) libraryDiffScroll = start;
        libraryBrowser?.RequestDetails(start, CalculateLibraryRating, LibrarySettings.ScanStandardMaps,
            !LibraryUsesProjects && libraryCollection is null && string.IsNullOrWhiteSpace(libraryQuery));
        bool checking = CheckingVersion(group);
        var versions = checking ? null : SelectedVersions;
        var pending = new List<LibraryMap>();
        for (int i = start; i < Math.Min(group.Count, start + count); i++)
        {
            var diff = display.Detail(i);
            if (diff is null) continue;
            if (display.TryGetDetailRating(diff.Path, out var rankedStars))
            {
                if (!libraryRatings.ContainsKey(diff.Path) && libraryRatings.Count >= 512)
                { string oldest = libraryRatings.Keys.First(); libraryRatings.Remove(oldest); libraryRatingsToRefresh.Remove(oldest); }
                libraryRatings[diff.Path] = rankedStars; libraryRatingsToRefresh.Remove(diff.Path);
            }
            if (libraryBrowser is { IsPreview: true } && diff.Mode == 2 && (!libraryRatings.ContainsKey(diff.Path) || libraryRatingsToRefresh.Contains(diff.Path)) && (diff.Path.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)
                || diff.Path.EndsWith(".catchdiff", StringComparison.OrdinalIgnoreCase))) pending.Add(diff);
            float y = firstY + (i - start) * 40;
            var row = new Rect(x - 4, y - 5, 296, 38);
            if (row.Contains(mouseX, mouseY)) c.Fill(row, Chrome(0x2B3542, HoverSurface), 4);
            hits.Add(new(row, () => OpenSelectedLibraryMap(diff, selectDifficulty: true), true));
            libraryRatings.TryGetValue(diff.Path, out var stars);
            var file = versions?.ByPath.GetValueOrDefault(diff.Path);
            bool pendingCheck = versions is null && ActiveBeatmapUpdates is not null && HasOnlineDifficulties(group) && diff.CanCheckOnline;
            bool hasStatus = diff.ReferenceSearching || diff.ExternalMissing || diff.Mode != 2 || file is not null || pendingCheck;
            float center = row.Y + row.Height / 2;
            float nameY = center - (17 + (hasStatus ? 14 : 0)) / 2f, statusY = nameY + 17;
            if (stars >= 6.7) c.Circle(x + 11, center, 11, 0xE7EBF2);
            c.Image(Path.Combine(AppContext.BaseDirectory, "assets", "icons", "osu", "RulesetCatch.png"), new(x, center - 11, 22, 22), DifficultyColour(stars));
            c.Text(diff.Difficulty, x + 32, nameY, 13, diff.ExternalMissing || diff.ReferenceSearching ? Chrome(0x718092, Muted) : Foreground, 200);
            if (diff.ReferenceSearching) c.Text(L.Get("sync.searchingReference"), x + 32, statusY, 10, Muted, 200);
            else if (diff.ExternalMissing) c.Text(L.Get("sync.missingBadge"), x + 32, statusY, 10, Chrome(0x718092, Muted), 200);
            else if (file is not null)
            {
                if (file.State == BeatmapVersionState.Local) localUpdateRows.Add((row, file));
                if (diff.Mode != 2)
                    c.Text(diff.Mode == 0 ? L.Get("sync.readOnlyStandard") : L.Get("sync.readOnlyMode", diff.Mode), x + 32, statusY, 10, Muted, 118);
                float indent = diff.Mode == 2 ? 0 : 124;
                c.Text(VersionLabel(file.State), x + 32 + indent, statusY, 10, file.State switch
                {
                    BeatmapVersionState.Current => MatchedColour,
                    BeatmapVersionState.Available => UpdateColour,
                    BeatmapVersionState.Unavailable => Muted,
                    _ => Gold
                }, 254 - indent);
            }
            else if (diff.Mode != 2) c.Text(diff.Mode == 0 ? L.Get("sync.readOnlyStandard") : L.Get("sync.readOnlyMode", diff.Mode), x + 32, statusY, 10, Muted, 200);
            else if (pendingCheck)
                c.Text(L.Get(checking ? "library.beatmap.checking" : "library.beatmap.unchecked"), x + 32, statusY, 10, checking ? UpdateColour : Muted, 254);
            c.Text(stars is null ? "—" : stars.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "★", x + 238, center - 8, 12, Foreground, 60);
        }
        DrawLibraryScrollbar(c, new(width - 16, firstY, 8, count * 40), start, group.Count, count, true);
        if (ratingTask is null && !libraryPointerActive)
        {
            if (pending.Count > 0)
            {
                long revision = libraryRatingRevision;
                libraryRatingKey = libraryBrowser?.Selected?.Key; libraryRatingCompleted = 0; libraryRatingTotal = pending.Count;
                ratingTask = Task.Run(() =>
                {
                    var result = new Dictionary<string, double?>();
                    foreach (var entry in pending) { result[entry.Path] = CalculateLibraryRating(entry); Interlocked.Increment(ref libraryRatingCompleted); }
                    return (revision, result);
                });
            }
        }
    }
    private static double? CalculateLibraryRating(LibraryMap entry)
    {
        if (entry.Mode != 2 || !(entry.Path.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)
            || entry.Path.EndsWith(".catchdiff", StringComparison.OrdinalIgnoreCase))) return null;
        try
        {
            var fingerprint = ratingCache.Fingerprint(entry.Path);
            var cached = ratingCache.Read(entry.Path);
            if (cached is { Length: 8 } && BitConverter.ToDouble(cached) is var cachedStars && double.IsFinite(cachedStars) && cachedStars >= 0)
                return ratingCache.Fingerprint(entry.Path) == fingerprint ? cachedStars : null;
            bool project = entry.Path.EndsWith(".catchdiff", StringComparison.OrdinalIgnoreCase);
            var document = project ? ProjectSerializer.ReadFile(entry.Path) : OsuBeatmapReader.ReadFile(entry.Path);
            var converted = CatchStreamConverter.Convert(document);
            var exported = project && converted.Success ? OsuBeatmapWriter.Serialize(document) : null;
            var objects = converted.Success ? CatchDifficultyObjects.Create(exported?.ReadBack ?? document) : converted.Objects;
            double? stars = converted.Success ? CatchDifficultyCalculator.Calculate(objects, document.CircleSize).StarRating : null;
            if (ratingCache.Fingerprint(entry.Path) != fingerprint) return null;
            if (stars is { } value) ratingCache.Write(entry.Path, fingerprint, BitConverter.GetBytes(value));
            return stars;
        }
        catch (Exception) { return null; }
    }
    private void LibraryTextField(ICanvas c, int index, string label, string value, float y)
    {
        float right = librarySettingsOpen ? SettingsContentX + SettingsContentWidth + 32 : width;
        float x = librarySettingsOpen ? SettingsContentX : 32;
        float textSize = librarySettingsOpen ? SettingsTextSize : 14;
        c.Text(label, x, y, textSize, Foreground, right - x - 32, true);
        var rect = new Rect(x, y + 28, right - x - (index < 2 || index == 4 ? 184 : 32), librarySettingsOpen ? SettingsControlHeight : 42);
        float radius = librarySettingsOpen ? 4 : 5;
        c.Fill(rect, Surface, radius); c.Stroke(rect, libraryField == index ? Accent : Grid, radius: radius);
        string inputKey = "library:" + index;
        DrawInputText(c, new(x + 12, librarySettingsOpen ? rect.Y + (rect.Height - 20) / 2 : y + 40, rect.Width - 24, 20), value, textSize, libraryField == index, inputKey);
        hits.Add(new(rect, () => { libraryField = index; FocusInput(inputKey, value, mouseX); }, true));
        if (index < 2 || index == 4)
        {
            Action browse = index == 4 ? () => RequestDefaultSkinArchive?.Invoke() : () => RequestLibraryFolder?.Invoke(index == 0);
            var browseBounds = new Rect(right - 168, rect.Y, 136, rect.Height);
            if (librarySettingsOpen) SettingsButton(c, browseBounds, L.Get("library.browse"), browse);
            else Button(c, browseBounds, L.Get("library.browse"), browse, fontSize: textSize);
        }
    }
    public bool LibraryLoading => libraryDeleteCheck is { IsCompleted: false } || libraryRecycleTask is not null
        || libraryStartupTask is not null || osuCollectionsTask is not null || LibraryVisible && libraryDatabase is not null && searchTaskQuery != LibrarySearchKey || scanTask is not null || searchTask is not null || ratingTask is not null || libraryBrowser is { Loading: true };
    public bool LibraryTextFocused => (LibraryVisible || librarySettingsOpen || ExportVisible) && libraryField >= 0 && !ErrorVisible && !DiscardConfirmationVisible;
    public int LibraryInputField => LibraryTextFocused ? libraryField : -1;
    public Action? RequestPasteLibrary { get; set; }
    private bool SelectLibraryInputAt(float x, float y)
    {
        if (librarySettingsOpen && !FirstRunSetupVisible && settingsCategory == SettingsCategory.Workspace && !workspaceScrollBounds.Contains(x, y)) return false;
        foreach (int index in (FirstRunSetupVisible ? firstRunStep == 0 ? new[] { 0, 1 } : firstRunStep == 1 ? new[] { 4 } : Array.Empty<int>()
            : collectionDialogOpen ? new[] { 6 } : ExportVisible ? new[] { 3 } : librarySettingsOpen ? settingsColourIndex >= 0 ? new[] { 5 } : new[] { 0, 1, 4, 7 } : new[] { 2 }))
        {
            string key = "library:" + index;
            if (!textLayouts.TryGetValue(key, out var layout)) continue;
            var bounds = layout.Content;
            if (x < bounds.X - 12 || x > bounds.Right + 12 || y < bounds.Y - 12 || y > bounds.Bottom + 12) continue;
            libraryField = index;
            SelectInput(key, LibraryFieldValue);
            return true;
        }
        return false;
    }
    public void PasteLibraryText(string text, int expectedField = -1)
    {
        if (!LibraryTextFocused || expectedField >= 0 && libraryField != expectedField) return;
        ResetTextCaret();
        string value = new(text.Where(c => !char.IsControl(c)).ToArray());
        LibraryFieldValue = InsertInput("library:" + libraryField, LibraryFieldValue, value, 4096);
    }
    private void LibraryKey(int key, bool ctrl, bool shift)
    {
        if (collectionDialogOpen)
        {
            if (key == 27) { CloseCollectionDialog(); return; }
            if (key == 13) { CommitCollectionDialog(); return; }
            if (key == 116 || ctrl && key == 70) return;
        }
        if (updatesPage) { if (key == 27) updatesPage = false; return; }
        if (key == 27 && settingsColourIndex >= 0) { CancelSettingsColourPicker(); return; }
        if (key == 27) FinishVolumeDrag();
        if (key == 27) { if (contextItems.Count > 0) contextItems.Clear(); else if (libraryField >= 0) libraryField = -1; else if (librarySettingsOpen) CloseSettings(); else if (resourcePage) resourcePage = false; else ShowLibraryExitConfirmation(); return; }
        if (key == 116 && !librarySettingsOpen)
        {
            if (!FirstRunSetupVisible)
            {
                PauseVersionChecks();
                libraryVersions.Clear();
                BeatmapUpdates?.Refresh();
                StartLibraryScan();
            }
            return;
        }
        if (!librarySettingsOpen && ctrl && key == 70) { libraryField = 2; SelectInput("library:2", libraryQuery); return; }
        if (key == 13 && libraryField < 0 && !librarySettingsOpen && !resourcePage && libraryBrowser?.Selected?.Map is { } map)
        { OpenSelectedLibraryMap(map); return; }
        if (libraryField < 0) return;
        if (key == 13 && libraryField == 5)
        {
            if (CommitSettingsColourHex() && customThemePreview is null) CloseSettingsColourPicker();
            return;
        }
        if (ctrl && key == 86) { RequestPasteLibrary?.Invoke(); return; }
        string value = LibraryFieldValue;
        if (InputKey("library:" + libraryField, ref value, key, ctrl, shift, 4096)) LibraryFieldValue = value;
        if (key == 13) libraryField = -1;
    }
    private string LibraryFieldValue
    {
        get => libraryField switch { 0 => draftWorkspace, 1 => draftOsuRoot, 2 => libraryQuery, 3 => exportName, 4 => draftDefaultSkin, 5 => settingsColourHex, 6 => collectionDialogText, 8 => shortcutQuery, 7 => draftMapperUsernames, _ => "" };
        set { switch (libraryField) { case 8: shortcutQuery = value; workspaceScroll = 0; break; case 7: draftMapperUsernames = value; break; case 0: draftWorkspace = value; break; case 1: draftOsuRoot = value; break; case 2: libraryQuery = value; libraryScroll = 0; libraryResultsReady = false; QueueLibrarySearch(); RememberLibraryPosition(); break; case 3: exportName = value; break; case 4: draftDefaultSkin = value; break; case 6: collectionDialogText = value; collectionDialogScroll = 0; collectionDialogError = ""; break; case 5: EditSettingsColourHex(value); break; } }
    }
}
