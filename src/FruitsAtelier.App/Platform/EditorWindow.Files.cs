using L = FruitsAtelier.Localization.Strings;
using FruitsAtelier.App.Audio;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Platform;

internal sealed partial class EditorWindow
{
    private AudioTransport audio = new();
    private readonly HitsoundPlayer hitsounds = new(AppLog.Write);
    private readonly HitsoundPlayer libraryAudition = new(AppLog.Write);
    private LibraryMusic? libraryMusic;
    private string? projectPath;
    private Action? pendingStartupFiles;

    private void CompleteStartupFiles()
    {
        if (view.AcknowledgementsVisible || view.FirstRunSetupVisible) return;
        var pending = pendingStartupFiles;
        pendingStartupFiles = null;
        pending?.Invoke();
    }
    private static string Artifacts => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(AppLog.Path)!, ".."));

    private void ConfigureFiles()
    {
        view.SupportsAudioDiagnostics = true;
        view.RequestAudioDiagnosticRestart = RestartAudioSettings;
        view.AudioDiagnosticStatus = () => !AudioDiagnosticLog.Requested ? "audioDiagnostic.inactive"
            : AudioDiagnosticCapture.Failed || AppLog.Failed ? "audioDiagnostic.failed"
            : AudioDiagnosticCapture.LimitReached || AppLog.LimitReached ? "audioDiagnostic.limit" : "audioDiagnostic.active";
        view.CurrentAudioDiagnosticProfile = () => AudioDiagnosticProfile.Select(AudioDiagnosticLog.Requested, AudioDiagnosticCapture.Profile).Name;
        view.RequestAudioDiagnosticMarker = () => audio.MarkDiagnosticIssue();
        if (AudioDiagnosticLog.CaptureDirectory is { Length: > 0 } capture)
        {
            view.RequestAudioDiagnosticFolder = () => FileOperation(() =>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(capture) { UseShellExecute = true }));
            view.RequestAudioDiagnosticExport = () => AudioDiagnosticCapture.ExportAsync(capture, new
            {
                view.LibrarySettings.AudioDiagnostics, view.LibrarySettings.AudioDiagnosticProfile,
                view.LibrarySettings.AudioDiagnosticFrames, view.LibrarySettings.LowLatencyDisplay,
                view.LibrarySettings.TestplayLatency, view.ActiveTestplayLatency,
                view.LibrarySettings.MasterVolume, view.LibrarySettings.SongVolume, view.LibrarySettings.HitsoundVolume,
                audio.PlaybackSpeed, audio.PositionMs, audio.IsPlaying,
                editorLogDropped = AppLog.Dropped, editorLogFailed = AppLog.Failed,
                editorLogLimitReached = AppLog.LimitReached,
                displayOverride = Environment.GetEnvironmentVariable("FRUITSATELIER_DISPLAY_PROFILE")
            });
        }
        view.DecodePaletteImage = Rendering.D2DCanvas.DecodeStoryboardImage;
        view.RequestMediaFile = (video, answer) => answer(MapFileDialog.Select(hwnd, false, L.Get("media.choose"),
            L.Get(video ? "media.video" : "media.background") + "\0" + (video ? "*.mp4;*.avi;*.flv;*.mov;*.wmv;*.m4v;*.mpg;*.mpeg;*.mkv;*.webm" : "*.jpg;*.jpeg;*.png;*.bmp") + "\0\0"));
        view.RequestSyncFile = answer => answer(MapFileDialog.Select(hwnd, false, L.Get("sync.chooseFile"), MapFileDialog.OsuFilter));
        view.RequestSyncAudio = answer => answer(MapFileDialog.Select(hwnd, false, L.Get("sync.chooseAudio"), MapFileDialog.AudioFilter));
        view.RequestCollaborationCsv = (title, filename, answer) => FileOperation(() =>
            answer(MapFileDialog.Select(hwnd, filename is not null, title, "CSV (*.csv)\0*.csv\0\0", filename, "csv")));
        view.RequestPausePlayback = () => audio.Pause();
        audio.Hitsounds = hitsounds;
        view.RequestAudioVolume = (song, hit) =>
        {
            audio.SongVolume = song;
            if (setupAudio is not null) setupAudio.SongVolume = song;
            if (libraryMusic is not null) libraryMusic.Volume = song;
            hitsounds.Volume = hit;
            libraryAudition.Volume = hit;
        };
        view.RequestSetupAudio = ControlSetupAudio;
        view.RequestSetupFinished = () => TransitionStartupWindow(() =>
        {
            CompleteStartupFiles(); FitEditorWindow(); SetFullscreen(view.LibrarySettings.Fullscreen);
        });
        view.RequestAcknowledgementsAccepted = () => TransitionStartupWindow(() =>
        {
            if (view.FirstRunSetupVisible) FitSetupWindow();
            else { CompleteStartupFiles(); FitEditorWindow(); SetFullscreen(view.LibrarySettings.Fullscreen); }
        });
        view.RequestSetupLink = url => FileOperation(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }));
        view.RequestVisitOsuWeb = view.RequestSetupLink;
        view.RequestAudioPreference = () => FileOperation(() => view.LibrarySettings.Save());
        view.RequestViewPreference = () => FileOperation(() => view.LibrarySettings.Save());
        view.ApplyAudioVolume();
        view.HitsoundLookaheadMs = 250;
        view.RequestScheduleHitsound = hitsounds.Schedule;
        view.RequestHitsound = hitsounds.PlayImmediate;
        view.RequestAuditionHitsound = hitsounds.PlayAudition;
        view.RequestRecycleHitsoundingFiles = SystemTrash.Recycle;
        view.RequestStartLibraryAudition = (sound, token) =>
        {
            token.ThrowIfCancellationRequested(); libraryAudition.Volume = hitsounds.Volume;
            return Task.FromResult(libraryAudition.PlayExclusiveAudition(sound));
        };
        view.RequestStopLibraryAudition = libraryAudition.Stop;
        view.RequestTestplayMenuLoop = hitsounds.SetMenuLoop;
        view.RequestWaveform = WaveformDecoder.Load;
        view.RequestMemoryWaveform = WaveformDecoder.LoadMemory;
        view.RequestPrepareHitsound = hitsounds.Prepare;
        view.RequestPreloadHitsounds = documents => hitsounds.PreloadProject(documents, view.HitsoundSkinFolders);
        view.PreloadProjectHitsounds();
        view.RequestStopHitsounds = hitsounds.Stop;
        view.RequestLanguagePreference = language => FileOperation(() => FruitsAtelier.Localization.LanguagePreference.SaveLanguage(language));
        view.RequestOpen = () => FileOperation(() =>
        {
            string? path = MapFileDialog.Select(hwnd, false, L.Get("files.open"), MapFileDialog.OpenFilter);
            if (path is not null)
            {
                if (FadArchive.IsPackage(path)) OpenPath(path);
                else ConfirmDiscard(() => OpenPath(path));
            }
        });
        view.RequestNewProject = () => ConfirmDiscard(() =>
        {
            ResetAudio(); projectPath = null; view.NewProject(); view.CloseLibrary();
        });
        view.RequestHitsoundSource = () => FileOperation(() =>
        {
            string? path = MapFileDialog.Select(hwnd, false, L.Get("copier.choose"), MapFileDialog.OsuFilter);
            if (path is not null) view.SetHitsoundSource(HitsoundCopier.ReadSource(path));
        });
        view.RequestPasteHitsoundName = () => view.PasteHitsoundName(Native.ReadClipboardText(hwnd));
        view.RequestImportDifficulty = () => FileOperation(() =>
        {
            if (!view.PrepareFileOperation()) return;
            string? path = MapFileDialog.Select(hwnd, false, L.Get("project.import"), MapFileDialog.DifficultyImportFilter);
            if (path is not null)
            {
                view.ImportDifficultyFile(path);
            }
        });
        view.CanReuseDifficultyAudio = path => audio.CanReuse(path);
        view.RequestPauseForDifficultyChange = async () =>
        {
            var transport = audio;
            difficultyAudioPausing = true;
            try
            {
                transport.Pause();
                await transport.WaitForCommandsAsync().ConfigureAwait(false);
                return transport.PositionMs;
            }
            finally { difficultyAudioPausing = false; }
        };
        view.RequestDifficultyChanged = () =>
        {
            if (view.ReusingDifficultyAudio && audio.CanReuse(view.Document.AudioPath))
            {
                view.ResetHitsounds(); PollAudio(); return;
            }
            view.ResetDifficultyAudioState();
            ResetAudio();
            if (!string.IsNullOrWhiteSpace(view.Document.AudioPath)) { audio.Load(view.Document.AudioPath); audio.Seek(view.PlayheadMs); }
            PollAudio();
        };
        view.RequestSave = () => FileOperation(view.SaveProject);
        view.RequestExport = view.ShowWorkspaceExport;
        ConfigureLibrary();
        view.RequestRecordingPlay = time => { audio.Seek(time); audio.Play(); };
        view.RequestTogglePlayback = () =>
        {
            if (audio.IsPlaying) { audio.Pause(); view.ResetHitsounds(); }
            else { view.PrimeScheduledHitsounds(audio.PositionMs >= audio.DurationMs - 1 ? 0 : audio.PositionMs); audio.Play(); }
            PollAudio();
        };
        view.RequestPlaybackSpeed = speed => audio.SetPlaybackSpeed(speed, view.PlaybackAdjustPitch);
        audio.SetPlaybackSpeed(view.PlaybackSpeed, view.PlaybackAdjustPitch);
        view.RequestSeek = time =>
        {
            if (!audio.CanPlay) return;
            if (audio.IsPlaying) view.PrimeScheduledHitsounds(Math.Clamp(time, 0, audio.DurationMs));
            else view.ResetHitsounds();
            audio.Seek(time);
        };
    }

    private void FileOperation(Action operation)
    {
        try { operation(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or NotSupportedException or System.Text.Json.JsonException or Microsoft.Data.Sqlite.SqliteException)
        {
            view.SetNotice(L.Get("files.failed", L.Localized(error.Message)));
            AppLog.Write(error.ToString());
            if (Native.GetCapture() == hwnd) Native.ReleaseCapture();
            view.ShowError(L.Reformat(error.Message));
        }
        UpdateTitle(); Invalidate();
    }

    private void OpenPath(string path)
    {
        if (FadArchive.IsPackage(path)) { view.BeginFadImport(path); return; }
        if (FazArchive.IsPackage(path))
        {
            view.BeginFazOpen(path, () => { projectPath = null; ResetAudio(); if (!string.IsNullOrWhiteSpace(view.Document.AudioPath)) audio.Load(view.Document.AudioPath); });
            return;
        }
        if (Path.GetExtension(path).Equals(".catchdiff", StringComparison.OrdinalIgnoreCase))
        {
            view.LoadWorkspace(WorkspaceProject.Open(Path.GetDirectoryName(path)!));
            ResetAudio(); if (!string.IsNullOrWhiteSpace(view.Document.AudioPath)) audio.Load(view.Document.AudioPath); return;
        }
        var session = LibraryOperations.ImportPath(path, view.LibrarySettings);
        view.LoadWorkspace(session);
        view.RefreshLibrary();
        projectPath = Path.GetExtension(path).Equals(".catchproj", StringComparison.OrdinalIgnoreCase) ? path : null;
        ResetAudio();
        if (!string.IsNullOrWhiteSpace(view.Document.AudioPath)) audio.Load(view.Document.AudioPath);
        AppLog.Write($"Opened project: {path}; difficulties={session.Project.Difficulties.Count}");
    }

    private void SaveProject(Action continuation)
        => view.BeginWorkspaceSave(saved => { if (saved) FileOperation(continuation); });

    internal static void CopyResources(MapDocument document, string destinationDirectory, MapDocument exportedDocument)
        => BeatmapResources.Copy(document, destinationDirectory, exportedDocument);

    private static string SafeName(string name)
    {
        string result = new(name.Where(c => !Path.GetInvalidFileNameChars().Contains(c)).Take(100).ToArray());
        return string.IsNullOrWhiteSpace(result) ? L.Get("files.untitled") : result.Trim().TrimEnd('.');
    }

    private bool resettingAudio;
    private volatile bool difficultyAudioPausing;

    private void ResetAudio()
    {
        long started = view.Performance.Start();
        resettingAudio = true;
        try
        {
            view.ResetHitsounds();
            audio.Dispose();
            audio = new AudioTransport { Hitsounds = hitsounds };
            audio.SetPlaybackSpeed(view.PlaybackSpeed);
            view.ApplyAudioVolume();
        }
        finally { resettingAudio = false; view.Performance.End(Editor.EditorPerformanceStage.AudioReset, started); }
    }

    private AudioState? displayedAudioState;

    private void PollAudio()
    {
        // Disposing audio can pump STA window messages; the retiring clock must not initialize the new difficulty.
        if (resettingAudio || difficultyAudioPausing) return;
        PollSetupAudio();
        // During immediate presentation another WM_PAINT would bypass the interruptible DXGI wait.
        // The window timer still polls idle library and workspace updates.
        bool repaint = !painting || (view.IsTestplaying
            ? view.ActiveTestplayLatency == TestplayLatencyMode.Compatibility
            : !ImmediatePresentation);
        if (repaint && (view.LibraryVisible || view.WorkspaceSession is not null || view.AudioProjectCreating ||
            view.SliderConversionBusy || view.SliderMultiplierValidationBusy || view.StarRatingsRefreshing)) Invalidate();
        if (!string.Equals(audio.FilePath, view.Document.AudioPath, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(view.Document.AudioPath)) ResetAudio();
            else audio.Load(view.Document.AudioPath);
        }
        var state = audio.State;
        string? error = state.Error is null ? null : L.Reformat(state.Error);
        bool changed = state.IsPlaying || state.IsLoading || view.AudioReady != state.CanPlay
            || view.AudioPlaying != state.IsPlaying || view.AudioLoading != state.IsLoading
            || Math.Abs(view.AudioDurationMs - state.DurationMs) > 0.5
            || error is not null && error != view.AudioNotice
            || state.CanPlay && Math.Abs(view.PlayheadMs - state.PositionMs) > 1;
        if (!changed) return;
        audio.TracePresentation(view.PlayheadMs, view.AudioPlaying, state);
        view.UpdateTransport(state.PositionMs, state.DurationMs, state.CanPlay, state.IsPlaying, state.IsLoading,
            error, state.FilePath, state.PositionTimestampMs, state.OutputBufferAheadMs);
        displayedAudioState = state;
        if (repaint) Invalidate();
    }
}
