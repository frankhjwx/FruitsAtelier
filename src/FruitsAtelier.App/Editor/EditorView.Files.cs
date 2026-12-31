using L = FruitsAtelier.Localization.Strings;
using FruitsAtelier.Core;
using FruitsAtelier.App.Platform;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    public Action? RequestOpen { get; set; }
    public Action? RequestNewProject { get; set; }
    public Action? RequestImportDifficulty { get; set; }
    public Action? RequestDifficultyChanged { get; set; }
    public Func<string?, bool>? CanReuseDifficultyAudio { get; set; }
    public bool ReusingDifficultyAudio { get; private set; }
    public Func<Task<double>>? RequestPauseForDifficultyChange { get; set; }
    private Task<double>? difficultyPauseTask;
    private int difficultyPauseTarget;
    public Action? RequestSave { get; set; }
    public Action? RequestExport { get; set; }
    public Action? RequestTogglePlayback { get; set; }
    public Action<double>? RequestSeek { get; set; }
    public bool AudioReady { get; private set; }
    public bool AudioPlaying { get; private set; }
    public bool AudioLoading { get; private set; }
    public string AudioNotice { get; private set; } = L.Get("editor.audio.notLoaded");
    public double AudioDurationMs { get; private set; }
    private bool initializeTransport;
    private int? pauseSnapDivisor;
    private double playbackLineFromBottom = 0.25;
    private bool pinPlayhead = true;
    public double TimelineDurationMs => Math.Max(Document.DurationMs, AudioDurationMs);
    private double EditableDurationMs => Math.Min(int.MaxValue, AudioReady ? TimelineDurationMs : Document.DurationMs);
    public bool CompensateTinyDroplets => compensateTinyDroplets;
    public CatchConversionResult Conversion { get { EnsureConversion(); return conversion!; } }
    private ImportedSlider? SelectedImportedSlider => Document.ImportedSliders.FirstOrDefault(s => s.Id == selection);
    private BananaShower? SelectedBananaShower => Document.BananaShowers.FirstOrDefault(s => s.Id == selection);

    public void LoadDocument(MapDocument document)
    {
        LoadProject(BeatmapProject.FromDocuments([document]));
    }

    public void LoadProject(BeatmapProject project, Guid? initialDifficultyId = null)
    {
        if (PatternEditingActive) throw new InvalidOperationException(L.Get("gallery.finishEditing"));
        ExitMultiview();
        if (MultiviewVisible) return;
        StopRecording();
        project.Validate();
        pendingExports.Clear();
        if (difficultyPauseTask is { } retiredPause) _ = retiredPause.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        difficultyPauseTask = null;
        if (SliderCanvasChoiceVisible || nativeDifficultyConflict is not null) AnswerDiscard(2);
        timingAlignmentChecksEnabled = false; timingAlignmentChecked.Clear();
        timingAlignmentPlan = null; timingAlignmentSource = null;
        StopDiscussions();
        patternRestoringTransport = null;
        if (MapTemplatesVisible) CloseMapTemplates(false);
        ClearFadReview();
        copiedPatternText = null; pendingPatternPaste = null; pendingPatternImport = null;
        objectClipboard = null; copiedCut = null; clipboardDifficulty = null; ObjectClipboardText = "";
        hitsoundingNotesClipboard = null; hitsoundingCopiedNotes = []; hitsoundingClipboardContainsNotes = false;
        foreach (var difficulty in project.Difficulties) WorkspaceTimingSynchronization.NormalizeDocument(difficulty.Document);
        CancelLegacyDropletRefresh();
        if (libraryOpenTask is { } retiredOpen)
            _ = retiredOpen.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        libraryOpenTask = null; libraryOpenCompleted = null; libraryOpenDifficultyPath = null; pendingLibraryDifficultyPath = null;
        CloseVersionHistory();
        CloseAimod();
        CloseMapsetVerifier();
        CloseHitsoundCopier();
        CloseSongSetup();
        CloseTimingSetup(); TimingPageVisible = false; timingApplyAll = false; timingBatch = null;
        collaborationField = collaborationError = "";
        collaborationSyncObjectSounds = true;
        collaborationIncludePastEnd = false;
        CloseCollaborationReport();
        if (collaborationTask is { } retiredCollaboration) _ = retiredCollaboration.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        collaborationTask = null; collaborationSnapshot = null; collaborationOwner = null;
        TimeJumpVisible = false;
        RotationVisible = rotationDragging = false;
        CloseBananaEdit(); bananaSegments.Clear();
        StreamDialogVisible = false;
        MergeDialogVisible = false;
        CloseVolumeDialog();
        CloseDistanceSnapDialog();
        HasEditorProject = true;
        var retiredCancellation = sliderBatchCancellation;
        retiredCancellation?.Cancel();
        if (sliderBatchTask is { } retiredTask)
            _ = retiredTask.ContinueWith(t => { _ = t.Exception; retiredCancellation?.Dispose(); }, TaskScheduler.Default);
        sliderBatchTask = null; sliderBatchCancellation = null;
        sliderImportTargets = []; sliderBatchErrors = []; sliderDialogHits.Clear();
        if (sliderImportTask is { } retiredImport) _ = retiredImport.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        sliderImportTask = null; sliderSourceTargets = []; sliderSourceIndex = 0; SliderImportSourcePromptVisible = false;
        sliderSourceQuestions = null; sliderSourceCompensated = null; sliderImportWizard = false; rememberSliderImportChoice = false;
        WorkspaceSession = null; resourceErrors = [];
        var retiredSyncCancellation = syncCancellation;
        retiredSyncCancellation?.Cancel(); syncCancellation = null;
        if (syncTask is { } retiredSync) _ = retiredSync.ContinueWith(t => { _ = t.Exception; retiredSyncCancellation?.Dispose(); }, TaskScheduler.Default);
        else retiredSyncCancellation?.Dispose();
        syncTask = null; syncRetry = null; afterSynchronization = null; syncReviewRequested = false; syncSearching.Clear();
        syncStatuses.Clear(); syncMerges.Clear(); syncPage = null; syncModePrompt = syncSimplified = false; nextSyncCheck = DateTime.MaxValue;
        syncDifficulty = Guid.Empty; syncPreserveHistory = false;
        fileSyncPending = fileSearchMissing = false; acceptedFileCheck = null; nextMonitorConfiguration = DateTime.MinValue;
        syncRetainedReview.Clear();
        unreadableSyncRetries = 0;
        syncComparisons.Clear(); syncVisualMerge = null; syncResultPane = null; syncPreviewRevision++;
        resourceSnapshot = null; resourceReferences = null;
        if (resourceCheckTask is { } retiredResources)
        {
            retiredDifficultyWork.Add(retiredResources);
            _ = retiredResources.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        }
        resourceCheckTask = null;
        CancelInteraction();
        foreach (var difficulty in difficulties)
        {
            difficulty.RatingCancellation.Cancel();
            if (difficulty.RatingTask is { } rating) retiredDifficultyWork.Add(rating);
        }
        difficulties.Clear();
        difficulties.AddRange(project.Difficulties.Select(d => new DifficultySession(d)));
        activeDifficulty = Math.Max(0, difficulties.FindIndex(d => d.Id == initialDifficultyId));
        firstDifficultyTab = 0;
        difficultyTabsExpanded = false;
        difficultyTabOrder = []; difficultySortPending = true;
        difficultyTabsManuallyOrdered = false; pinnedDifficulties.Clear();
        RestoreMapEditingPreferences();
        tabPointer = false; tabRemainder = 0; revealDifficultyTabs = true;
        ProjectName = project.Name;
        projectNotes = savedProjectNotes = project.Notes; notesFocused = false; notesScroll = 0;
        notesUndo.Clear(); notesRedo.Clear(); ResetPatternDock();
        projectStructureDirty = false;
        ResetDifficultyView();
        PreloadProjectHitsounds();
    }

    private void ResetDifficultyView(bool prepareMediaInEditor = false, bool preserveMedia = false, bool preserveAudio = false, bool preserveMapsetState = false)
    {
        if (preserveMapsetState) SaveMapPanel();
        timingAlignmentPlan = null; timingAlignmentSource = null;
        RestoreTemporarySnap();
        RestoreSnapPreferences();
        RestoreMapPanel();
        hitsoundingSpan = Math.Clamp(EditingPreferences.HitsoundingSpan, 250, 10000);
        hitsoundingHeadRatio = Math.Clamp(EditingPreferences.HitsoundingHeadRatio, .05, .95);
        CloseAimod();
        ResetDeferredConversion();
        pauseSnapDivisor = null;
        nextFruitNewCombo = false;
        nextSounds = 0; soundEdge = null; timelineFruit = null;
        var document = Document;
        convertedSnapshot = null;
        ReleaseDifficultyCaches(preserveMedia, preserveMapsetState);
        mediaPreparationInEditor = prepareMediaInEditor;
        Select(Guid.Empty);
        tool = Tool.Select;
        menu = -1;
        ResetView();
        playhead = viewStart = 0;
        ResetLazerPresentation();
        if (!preserveAudio)
            ResetDifficultyAudioState();
        pinPlayhead = true;
        StatusMessage = L.Get("editor.status.documentOpened", document.Name, document.TimingPoints.Count);
        RefreshLoadedAimod();
        EnsureMapsetVerifierReport();
    }

    public BeatmapProject CaptureProject() => CaptureProject(null);

    private BeatmapProject CaptureProject(DifficultySession? only) => new()
    {
        Name = ProjectName, Notes = projectNotes,
        Difficulties = difficulties.Select(d => d.Capture(saved: only is not null && d != only)).ToList()
    };

    public void ResetDifficultyAudioState()
    {
        ReleaseWaveform();
        AudioReady = AudioPlaying = false;
        initializeTransport = AudioLoading = !string.IsNullOrWhiteSpace(Document.AudioPath);
        AudioDurationMs = 0;
        AudioNotice = L.Get(AudioLoading ? "editor.audio.loading" : "editor.audio.notLoaded");
    }

    private MapDocument NewAuthoringDocument()
    {
        var document = new MapDocument
        {
            IsDemo = false, DerandomizeFSliderDroplets = LibrarySettings.DerandomizeNewProjects, RandomizeNewSliders = !LibrarySettings.DerandomizeNewProjects,
            DerandomizeDropletsForHardRock = LibrarySettings.DefaultDropletHardRock,
            RandomizeDropletStrength = LibrarySettings.DefaultDropletStrength, RandomizeDropletSeed = LibrarySettings.DefaultDropletSeed
        };
        SongSetup.Set(document, "General", "Mode", "2");
        foreach (var (key, value) in new[]
        {
            ("AudioLeadIn", "0"), ("PreviewTime", "-1"), ("Countdown", "1"), ("CountdownOffset", "0"),
            ("SampleSet", "Normal"), ("StackLeniency", "0.7"), ("LetterboxInBreaks", "0"),
            ("WidescreenStoryboard", "0"), ("EpilepsyWarning", "0")
        }) SongSetup.Set(document, "General", key, value);
        SongSetup.Set(document, "Metadata", "Title", document.Name);
        SongSetup.Set(document, "Metadata", "TitleUnicode", document.Name);
        SongSetup.Set(document, "Metadata", "Version", L.Get("project.defaultDifficulty", 1));
        SongSetup.Set(document, "Metadata", "BeatmapID", "0");
        SongSetup.Set(document, "Metadata", "BeatmapSetID", "-1");
        SongSetup.Set(document, "Difficulty", "HPDrainRate", "5");
        SongSetup.Set(document, "Difficulty", "OverallDifficulty", "5");
        document.TimingPoints.Add(new TimingPoint { TimeMs = document.TimingOffsetMs, BeatLengthMs = document.BeatLengthMs, SourceOrder = 0 });
        return document;
    }

    public void NewProject()
    {
        var document = NewAuthoringDocument();
        LoadProject(BeatmapProject.FromDocuments([document]));
    }

    public bool SwitchDifficulty(int index)
        => SwitchDifficultyCore(index, reloadAudio: true);

    private bool SwitchDifficultyCore(int index, bool reloadAudio)
    {
        if (MultiviewVisible || difficultyPauseTask is not null) return false;
        if (workspaceSaveTask is not null || syncCommitTask is not null) { NotifySynchronizationBlocked(); return false; }
        if (index < 0 || index >= difficulties.Count) return false;
        if (!syncBypass && WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(d => d.Id == difficulties[index].Id) is { } linked
            && WorkspaceSynchronization.NeedsReferenceSearch(linked)
            && DifficultySyncState(index) is WorkspaceSyncState.Local or WorkspaceSyncState.Current)
        {
            if (!SynchronizationBusy) RefreshSynchronization(quiet: true);
        }
        if (!syncBypass && WorkspaceSession is not null && ShowSyncProblem(index)) return false;
        if (index == activeDifficulty) return true;
        if (reloadAudio && AudioPlaying)
        {
            AudioPlaying = false;
            if (RequestPauseForDifficultyChange is { } pause)
            {
                difficultyPauseTarget = index;
                difficultyPauseTask = pause();
                PumpDifficultyPause();
                return true;
            }
            RequestPausePlayback?.Invoke();
        }
        if (!CommitCollaborationField()) return false;
        if (!PrepareFileOperation(allowDifficultySave: true)) return false;
        double currentPlayhead = playhead;
        double currentViewStart = viewStart;
        bool prepareMediaInEditor = !LibraryVisible && (mediaInitialPreparationComplete || mediaPreparationInEditor);
        string? mediaDirectory = StoryboardMediaDirectory(Document);
        bool preserveMedia = !LibraryVisible && mediaDirectory is not null
            && string.Equals(mediaDirectory, StoryboardMediaDirectory(difficulties[index].History.Document),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        bool preserveAudio = reloadAudio && AudioReady && !AudioLoading
            && FruitsAtelier.App.Media.MediaFileVersion.SamePath(Document.AudioPath, difficulties[index].History.Document.AudioPath)
            && CanReuseDifficultyAudio?.Invoke(difficulties[index].History.Document.AudioPath) == true;
        ResetHitsounds();
        activeDifficulty = index;
        collaborationField = collaborationError = ""; collaborationPanelScroll = 0;
        RevealDifficultyTab();
        ResetDifficultyView(prepareMediaInEditor, preserveMedia, preserveAudio, preserveMapsetState: true);
        playhead = currentPlayhead;
        viewStart = currentViewStart;
        if (reloadAudio)
        {
            ReusingDifficultyAudio = preserveAudio;
            try { RequestDifficultyChanged?.Invoke(); }
            finally { ReusingDifficultyAudio = false; }
        }
        return true;
    }

    private void PumpDifficultyPause()
    {
        if (difficultyPauseTask is not { IsCompleted: true } task) return;
        difficultyPauseTask = null;
        if (!task.IsCompletedSuccessfully)
        {
            if (task.Exception is { } error) SetNotice(error.GetBaseException().Message);
            return;
        }
        if (!double.IsFinite(task.Result)) return;
        playhead = Math.Clamp(task.Result, 0, TimelineDurationMs);
        SwitchDifficultyCore(difficultyPauseTarget, reloadAudio: true);
    }

    public static IReadOnlyList<string> DifficultyImportPatterns { get; } = ["*.osu", "*.fad", "*.catchdiff", "*.catchbackup"];

    public bool ImportDifficultyFile(string path)
    {
        if (FadArchive.IsPackage(path))
        {
            BeginFadImport(path);
            return false;
        }
        string extension = Path.GetExtension(path);
        bool compressed = extension.Equals(WorkspaceHistoryFile.Extension, StringComparison.OrdinalIgnoreCase);
        if (compressed || extension.Equals(".catchdiff", StringComparison.OrdinalIgnoreCase))
        {
            BeginNativeDifficultyImport(path, compressed);
            return false;
        }
        if (RejectPatternProjectOperation() || !PrepareFileOperation()) return false;
        var imported = OsuBeatmapReader.ReadFile(path);
        string? origin = Document.SourcePath ?? Document.AudioPath;
        if (origin is null) throw new InvalidDataException(L.Get("project.importResourcesRequired"));
        string directory = Path.GetDirectoryName(Path.GetFullPath(origin))!;
        WorkspaceProject.RejectLinks(directory);
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException(directory);
        string source = Path.GetFullPath(path);
        if (WorkspaceSynchronization.Paths.Equals(Path.GetDirectoryName(source), directory))
            return AddDifficulty(imported);
        string hash = WorkspaceProject.Hash(source);
        int existing = difficulties.FindIndex(d => d.Name == OsuBeatmapReader.Setting(imported, "Metadata", "Version")
            && d.History.Document.SourcePath is { } retained
            && WorkspaceSynchronization.Paths.Equals(Path.GetDirectoryName(retained), directory)
            && File.Exists(retained) && new FileInfo(retained).Length <= OsuBeatmapReader.MaximumFileBytes
            && WorkspaceProject.Hash(retained) == hash);
        if (existing >= 0) return SwitchDifficulty(existing);
        if (difficulties.Count >= 256) { SetNotice(L.Get("project.invalid")); return false; }

        // The retained .osu owns all relative media, storyboard and sample references after reopening.
        string target = Path.Combine(directory, Path.GetFileName(source));
        for (int suffix = 2; File.Exists(target) || Directory.Exists(target); suffix++)
            target = Path.Combine(directory, Path.GetFileNameWithoutExtension(source) + " (" + suffix + ").osu");
        WorkspaceProject.RejectLinks(source);
        File.Copy(source, target, overwrite: false);
        try
        {
            imported = OsuBeatmapReader.ReadFile(target);
            return AddDifficulty(imported);
        }
        finally
        {
            if (!difficulties.Any(d => WorkspaceSynchronization.Paths.Equals(d.History.Document.SourcePath, target)))
                File.Delete(target);
        }
    }

    public bool AddDifficulty(MapDocument? imported = null, bool faOnly = false,
        int? copyFrom = null, MapTemplate? template = null, string? difficultyName = null)
    {
        long started = Performance.Start();
        try { return AddDifficultyCore(imported, faOnly, copyFrom, template, difficultyName); }
        finally { Performance.End(EditorPerformanceStage.DifficultyAdd, started); }
    }

    private bool AddDifficultyCore(MapDocument? imported, bool faOnly, int? copyFrom, MapTemplate? template, string? difficultyName)
    {
        if (RejectPatternProjectOperation()) return false;
        if (!PrepareFileOperation()) return false;
        if (copyFrom is { } sourceIndex && (sourceIndex < 0 || sourceIndex >= difficulties.Count || imported is not null || template is not null)) return false;
        if (imported?.SourcePath is { } source)
        {
            int existing = difficulties.FindIndex(d =>
            {
                var entry = WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(e => e.Id == d.Id);
                return WorkspaceSynchronization.Paths.Equals(entry is null ? d.History.Document.SourcePath : WorkspaceSynchronization.Target(entry), source);
            });
            if (existing >= 0) return SwitchDifficulty(existing);
            WorkspaceAssociations.EnsureImport(WorkspaceSession, LibrarySettings.Workspace, source);
        }
        if (difficulties.Count >= 256) { SetNotice(L.Get("project.invalid")); return false; }
        var document = (imported ?? (copyFrom is { } index ? difficulties[index].History.Document : Document)).DeepClone();
        if (imported is not null) LibraryOperations.ApplyImportDropletDefaults(document, LibrarySettings);
        WorkspaceTimingSynchronization.NormalizeDocument(document);
        string name = imported is null ? L.Get("project.defaultDifficulty", difficulties.Count + 1)
            : OsuBeatmapReader.Setting(document, "Metadata", "Version") ?? L.Get("project.defaultDifficulty", difficulties.Count + 1);
        if (imported is null)
        {
            name = string.IsNullOrWhiteSpace(difficultyName) ? name : difficultyName.Trim();
            if (copyFrom is null)
            {
                document.HitsoundOverrides.Clear();
                document.CollaborationReferences = null;
                document.Fruits.Clear(); document.Tracks.Clear(); document.ImportedSliders.Clear(); document.BananaShowers.Clear();
                foreach (var period in OsuTimeline.Breaks(document)) OsuTimeline.RemoveBreak(document, period);
                document.IsDemo = false;
                foreach (var section in document.OriginalSections.Where(s => s.Name == "HitObjects")) section.Lines.Clear();
            }
            template?.Apply(document);
            var metadata = document.OriginalSections.FirstOrDefault(s => s.Name == "Metadata");
            if (metadata is null) { metadata = new OsuSection { Name = "Metadata" }; document.OriginalSections.Add(metadata); }
            metadata.Lines.RemoveAll(line => line.Split(':', 2)[0].Trim() is "Version" or "BeatmapID");
            metadata.Lines.Add("Version:" + name);
            metadata.Lines.Add("BeatmapID:0");
        }
        OsuBeatmapReader.Validate(document);
        var added = new ProjectDifficulty { Name = name, Document = document, FaOnly = faOnly };
        difficulties.Add(new DifficultySession(added));
        if (imported is null && WorkspaceSession is { } workspace)
            workspace.Manifest.Difficulties.Add(new WorkspaceDifficulty { Id = added.Id, Name = name, FaOnly = faOnly });
        projectStructureDirty = true;
        PreloadProjectHitsounds();
        bool switched = SwitchDifficulty(difficulties.Count - 1);
        if (switched && imported is not null) PrepareImportedSliders(false);
        return switched;
    }

    public void MarkSaved()
    {
        if (RejectPatternProjectOperation()) return;
        foreach (var difficulty in difficulties) difficulty.History.MarkSaved();
        projectStructureDirty = false; savedProjectNotes = projectNotes;
    }

    public void ChangeAudioPath(string path) => Edit(L.Get("editor.command.changeAudio"), () => Document.AudioPath = path);

    public bool PrepareFileOperation(bool allowDifficultySave = false, bool preserveMultiview = false)
    {
        if (MultiviewVisible && !preserveMultiview)
        {
            ExitMultiview();
            if (MultiviewVisible) return false;
        }
        if (RecordingVisible || MaskEditorVisible || MediaRefinementVisible || MediaEditingBusy || !CommitMediaOffset()) return false;
        if (ErrorVisible) return false;
        if (MapTemplatesVisible || addDifficultyConfirmation || nativeDifficultyConflict is not null) return false;
        if (CollaborationBusy) return false;
        if (!CommitCollaborationField()) return false;
        PumpLegacyDropletRefresh();
        if (LegacyDropletRefreshBusy) return false;
        if (AcknowledgementsVisible) return false;
        if (previousSaveRestore is not null) return false;
        if (FazVisible || LibraryOpening || AudioProjectCreating) return false;
        if (difficultySaveTask is not null && !allowDifficultySave) { NotifySynchronizationBlocked(); return false; }
        if (workspaceSaveTask is not null || syncCommitTask is not null) { NotifySynchronizationBlocked(); return false; }
        if (VersionHistoryVisible || SynchronizationVisible) return false;
        if (librarySettingsOpen || HitsoundCopierVisible || SongSetupVisible || ComboDialogVisible || DistanceSnapDialogVisible || TimingModal || RotationVisible) return false;
        if (!CommitTimingField()) return false;
        if (SliderMultiplierValidationBusy)
        { StatusMessage = L.Get("timing.sliderMultiplierChecking"); return false; }
        if (SliderDialogVisible || ErrorVisible) return false;
        if (draftBanana != Guid.Empty)
        {
            StatusMessage = L.Get("editor.status.bananaNeedsEnd");
            return false;
        }
        if (draftTrack != Guid.Empty) FinishCurve();
        if (draftTrack != Guid.Empty) return false;
        if (editField >= 0 && !CommitField()) return false;
        CancelInteraction();
        return true;
    }

    public void UpdateTransport(double positionMs, double durationMs, bool ready, bool playing, bool loading,
        string? error, string? filename, double? sampledAtMs = null, double? outputBufferAheadMs = null)
    {
        if (recording is { } panel)
        {
            AudioPlaying = playing;
            if (panel.UsingAudio && playing && double.IsFinite(positionMs))
            {
                panel.Position = positionMs;
                panel.ClockStart = TestplayRealtime - positionMs;
            }
            else if (panel.UsingAudio && !playing && (error is not null || positionMs >= durationMs - 1))
                panel.UsingAudio = false;
            return;
        }
        if (difficultyPauseTask is not null) return;
        if (PatternEditingActive && !string.Equals(filename, Document.AudioPath, StringComparison.OrdinalIgnoreCase)) return;
        PumpLegacyDropletRefresh();
        if (initializeTransport)
        {
            // A retiring audio session must not repaint the new difficulty's initial frame.
            if (!string.Equals(filename, Document.AudioPath, StringComparison.OrdinalIgnoreCase)) return;
            if (ready && !loading)
            {
                double initialPosition = Math.Clamp(playhead, 0, double.IsFinite(durationMs) ? Math.Max(0, durationMs) : 0);
                if (Math.Abs(positionMs - initialPosition) > .01) RequestSeek?.Invoke(initialPosition);
                positionMs = initialPosition;
                initializeTransport = false;
            }
            else if (!loading) initializeTransport = false;
        }
        transportSampleAt = sampledAtMs ?? TestplayRealtime;
        transportSamplePosition = positionMs;
        transportSampleLeadMs = outputBufferAheadMs;
        UpdateHitsounds(positionMs, ready && playing && !loading, filename);
        bool wasReady = AudioReady;
        if (playing && !AudioPlaying)
        {
            lazerSeekStarted = double.NegativeInfinity;
            ResumeTimingHelperFollow();
        }
        double previousPlayhead = playhead;
        AudioReady = ready; AudioPlaying = playing; AudioLoading = loading;
        AudioDurationMs = double.IsFinite(durationMs) ? Math.Max(0, durationMs) : 0;
        RefreshAimodAudio();
        AudioNotice = error ?? (loading ? L.Get("editor.audio.loading") : ready ? Path.GetFileName(filename) ?? L.Get("editor.audio.loaded") : L.Get("editor.audio.notLoaded"));
        if (ready && drag is not (DragKind.Timeline or DragKind.DifficultySeek) && !IsTestplaying)
        {
            double displayTime = TimingPageVisible && playing && !loading && sampledAtMs.HasValue
                ? TimingPlaybackPosition() : positionMs;
            playhead = Math.Clamp(displayTime, 0, TimelineDurationMs);
        }
        double previousViewStart = viewStart;
        if (playing || ready && !wasReady && (multiview is not { Independent: true } || pinPlayhead)) FollowPlayhead();
        if (playing && !IsLazerEditing) ContinueDragAfterNavigation(previousViewStart, previousPlayhead, shiftHeld, placementCtrl, requireStarted: true);
        if (testplay is not null && testplayWithAudio)
        {
            if (testplayDriver is null)
            {
                testplay!.UpdateAudio(positionMs, transportSampleAt, AudioDurationMs, ready, playing, loading,
                    error is not null, outputBufferAheadMs ?? 0);
                AdvanceTestplay();
            }
        }
        if (!ready || loading || error is not null || IsTestplaying) pauseSnapDivisor = null;
        if (!playing && pauseSnapDivisor is { } pauseDivisor)
        {
            pauseSnapDivisor = null;
            if (snap && !TimingPageVisible && !LibraryVisible && !librarySettingsOpen && !SongSetupVisible && !TimingModal)
                SeekTo(Math.Clamp(TimingMap.Snap(Document, positionMs, pauseDivisor), 0, AudioDurationMs));
        }
        RestorePatternTransportAfterLoad(ready, loading);
    }

    private void SeekTo(double time)
    {
        lazerSeekStarted = double.NegativeInfinity;
        pauseSnapDivisor = null;
        wheelPlayhead = double.NaN;
        playhead = Math.Clamp(time, 0, TimelineDurationMs);
        FollowPlayhead();
        ResetHitsounds();
        RequestSeek?.Invoke(playhead);
        StatusMessage = L.Get("editor.status.seek", Time(playhead), AudioReady ? "" : L.Get("editor.audio.notLoadedSuffix"));
    }

    private void FollowPlayhead()
    {
        if (ViewportFrozenByDrag && !IsLazerEditing) return;
        pinPlayhead = true;
        viewStart = playhead - plot.Height * EffectivePlaybackLineFromBottom / pixelsPerMs;
    }

    private void TogglePlayback()
    {
        if (!AudioPlaying && DeferMediaPlayback(false)) return;
        if (AudioReady)
        {
            if (!AudioPlaying) ResumeTimingHelperFollow();
            if (IsLazerEditing && !AudioPlaying && TestplayRealtime < lazerSeekStarted + 300)
                SeekTo(LazerPresentationTime);
            // Arm before the callback: hosts may publish the confirmed pause synchronously.
            pauseSnapDivisor = !IsLazerEditing && AudioPlaying && snap && !TimingPageVisible ? divisor : null;
            RequestTogglePlayback?.Invoke();
        }
        else StatusMessage = AudioLoading ? L.Get("editor.audio.stillLoading") : L.Get("editor.audio.loadFromFileMenu");
    }
}
