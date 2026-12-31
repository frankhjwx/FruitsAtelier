using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using FruitsAtelier.App.Audio;
using FruitsAtelier.App.Platform;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Desktop;

internal sealed partial class DesktopWindow : Window
{
    private readonly EditorControl editor = new();
    private readonly Panel editorRoot = new();
    private DesktopOsuBrowser? osuBrowser;
    private readonly DesktopAudio audio;
    private readonly DesktopHitsoundPlayer hitsounds;
    private readonly DesktopHitsoundPlayer libraryAudition;
    private readonly LibraryMusic libraryMusic = new(() => new DesktopHitsoundPlayer(), DesktopPaths.Log);
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private string? projectPath;
    private string? pendingStartupPath;
    private bool busy, allowClose, errorUiPrepared;
    private readonly DesktopRecoveryClose recoveryClose;
    private int playbackRequest;
    private WindowState windowedState;
    private bool fullscreenInitialized;
    private FruitsAtelier.App.Editor.EditorView View => editor.View;
    public DesktopWindow(string? initialPath, bool smokeCheck)
    {
        pendingStartupPath = initialPath;
        recoveryClose = new(editor.ReportUiFailure);
        audio = new(smokeCheck);
        hitsounds = new(smokeCheck); libraryAudition = new(smokeCheck);
        View.RequestAudioVolume = (song, hit) =>
        {
            audio.SetVolume(song);
            setupAudio?.SetVolume(song);
            libraryMusic.Volume = song;
            hitsounds.SetVolume(hit);
            libraryAudition.SetVolume(hit);
        };
        View.RequestSetupAudio = ControlSetupAudio;
        View.RequestSetupFinished = () => { ResizeForSetup(false); CompleteStartupFile(); View.RequestFullscreen?.Invoke(View.LibrarySettings.Fullscreen); };
        View.RequestAcknowledgementsAccepted = () =>
        {
            if (View.FirstRunSetupVisible) ResizeForSetup(true);
            else { ResizeForSetup(false); CompleteStartupFile(); View.RequestFullscreen?.Invoke(View.LibrarySettings.Fullscreen); }
            editor.Refresh();
        };
        View.RequestSetupLink = url => RunFile(() =>
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            return Task.CompletedTask;
        });
        View.RequestVisitOsuWeb = View.RequestSetupLink;
        View.RequestAudioPreference = () => RunFile(() => { View.LibrarySettings.Save(); return Task.CompletedTask; });
        View.RequestViewPreference = () => RunFile(() => { View.LibrarySettings.Save(); return Task.CompletedTask; });
        ConfigureOsuLinks();
        View.SupportsFullscreen = true;
        View.RequestScreenshot = CopyScreenshot;
        View.RequestFullscreen = enabled =>
        {
            if (View.FirstRunSetupVisible || View.AcknowledgementsVisible) return;
            if (enabled && WindowState != WindowState.FullScreen)
            {
                windowedState = WindowState;
                WindowState = WindowState.FullScreen;
            }
            else if (!enabled && WindowState == WindowState.FullScreen) WindowState = windowedState;
        };
        PropertyChanged += (_, change) => editor.RunUi(() =>
        {
            if (change.Property != WindowStateProperty) return;
            libraryMusic.SetMinimized(WindowState == WindowState.Minimized);
            if (!fullscreenInitialized || WindowState == WindowState.Minimized) return;
            lastWindowState = WindowState;
            var previous = change.GetOldValue<WindowState>();
            if (WindowState == WindowState.FullScreen && previous is WindowState.Normal or WindowState.Maximized)
                windowedState = previous;
            View.UpdateFullscreenState(WindowState == WindowState.FullScreen);
        });
        SizeChanged += (_, change) => editor.RunUi(() =>
        {
            if (!fullscreenInitialized || View.StartupDialogVisible || WindowState != WindowState.Normal) return;
            normalWidth = change.NewSize.Width; normalHeight = change.NewSize.Height;
        });
        View.ApplyAudioVolume();
        if (OperatingSystem.IsLinux()) View.HitsoundLookaheadMs = 225;
        View.RequestScheduleHitsound = (sound, time) =>
        {
            if (audio.HitsoundHostTime(time) is { } deadline) hitsounds.Schedule(sound, deadline);
        };
        View.RequestPrepareHitsound = hitsounds.Prepare;
        View.RequestHitsound = hitsounds.Play;
        View.RequestAuditionHitsound = async sound =>
        {
            try { await hitsounds.PrepareAndPlayAsync(sound); }
            catch (Exception error) { editor.RunUi(() => View.SetNotice(error.Message)); }
        };
        View.RequestRecycleHitsoundingFiles = SystemTrash.Recycle;
        View.RequestStartLibraryAudition = libraryAudition.PlayExclusiveAuditionAsync;
        View.RequestStopLibraryAudition = libraryAudition.Stop;
        View.RequestTestplayMenuLoop = hitsounds.SetMenuLoop;
        View.RequestWaveform = DesktopWaveformDecoder.Load;
        View.RequestMemoryWaveform = DesktopWaveformDecoder.LoadMemory;
        View.RequestPreloadHitsounds = documents => hitsounds.PreloadProject(documents, View.HitsoundSkinFolders);
        View.PreloadProjectHitsounds();
        View.RequestStopHitsounds = hitsounds.Stop;
        Width = 1440; Height = 900; MinWidth = 980; MinHeight = 620;
        editorRoot.Children.Add(editor); Content = editorRoot; Title = View.WindowTitle;
        View.RequestClearBrowserData = () =>
        {
            if (osuBrowser is not null) { editorRoot.Children.Remove(osuBrowser); osuBrowser = null; }
            DesktopOsuBrowser.Close();
            return DesktopOsuBrowser.ClearDataAsync();
        };
        AddHandler(PointerPressedEvent, (_, e) => editor.RunUi(() =>
        {
#if LINUX_HOST
            if (osuBrowser is { IsVisible: true }) DesktopOsuBrowser.FocusEditor();
#endif
            if (View.StartupHeaderDraggable && e.GetPosition(this).Y < (View.FirstRunSetupComplete ? 32 : 60) &&
                e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            { BeginMoveDrag(e); e.Handled = true; }
        }), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        string icon = Path.Combine(AppContext.BaseDirectory, "assets", "branding", "app-icon.png");
        if (File.Exists(icon)) Icon = new WindowIcon(icon);
        editor.Changed = UpdateTitle;
        View.RequestClose = Close;
        View.RequestLanguagePreference = language => RunFile(() => { FruitsAtelier.Localization.LanguagePreference.SaveLanguage(language); return Task.CompletedTask; });
        View.RequestHitsoundSource = () => RunFile(async () =>
        {
            var path = await Pick(L.Get("copier.choose"), ["*.osu"]);
            if (path is not null) View.SetHitsoundSource(HitsoundCopier.ReadSource(path));
        });
        View.RequestOpen = () => RunFile(async () =>
        {
            var path = await Pick(L.Get("files.open"), ["*.faz", "*.fad", "*.osz", "*.osu", "*.catchproj", "*.catchdiff"]);
            if (path is not null && (FadArchive.IsPackage(path) || await ConfirmDiscard())) await OpenPath(path);
        });
        View.RequestNewProject = () => RunFile(async () =>
        {
            if (!await ConfirmDiscard()) return;
            await audio.LoadAsync(null);
            if (View.ErrorVisible) return;
            projectPath = null; View.NewProject(); View.CloseLibrary();
        });
        View.RequestImportDifficulty = () => RunFile(async () =>
        {
            if (!View.PrepareFileOperation()) return;
            var path = await Pick(L.Get("project.import"), FruitsAtelier.App.Editor.EditorView.DifficultyImportPatterns.ToArray());
            if (path is not null)
            {
                if (View.ImportDifficultyFile(path))
                { await audio.LoadAsync(null); await audio.LoadAsync(View.Document.AudioPath); audio.Seek(View.PlayheadMs); PollAudio(); }
            }
        });
        View.DecodePaletteImage = ImageCache.DecodeStoryboard;
        View.RequestMediaFile = (video, answer) => RunFile(async () => answer(await Pick(L.Get("media.choose"),
            video ? ["*.mp4", "*.avi", "*.flv", "*.mov", "*.wmv", "*.m4v", "*.mpg", "*.mpeg", "*.mkv", "*.webm"] : ["*.jpg", "*.jpeg", "*.png", "*.bmp"])));
        View.RequestSyncFile = answer => RunFile(async () => answer(await Pick(L.Get("sync.chooseFile"), ["*.osu"])));
        View.RequestSyncAudio = answer => RunFile(async () => answer(await Pick(L.Get("sync.chooseAudio"), ["*.mp3", "*.ogg", "*.wav"])));
        View.RequestCollaborationCsv = (title, filename, answer) => RunFile(async () =>
            answer(filename is null ? await Pick(title, ["*.csv"]) : await SavePicker(title, "csv", filename)));
        View.CanReuseDifficultyAudio = path => audio.CanReuse(path);
        View.RequestPauseForDifficultyChange = () =>
        {
            playbackRequest++; setupPlayRequested = false;
            audio.Pause();
            return Task.FromResult(audio.State.PositionMs);
        };
        int difficultyAudioRequest = 0;
        View.RequestDifficultyChanged = () =>
        {
            int request = ++difficultyAudioRequest;
            if (View.ReusingDifficultyAudio && audio.CanReuse(View.Document.AudioPath))
            { View.ResetHitsounds(); PollAudio(); return; }
            View.ResetDifficultyAudioState();
            string? path = View.Document.AudioPath;
            double position = View.PlayheadMs;
            RunFile(async () =>
            {
                await audio.LoadAsync(null);
                if (request != difficultyAudioRequest) return;
                var loading = audio.LoadAsync(path);
                long generation = audio.LoadGeneration;
                await loading;
                if (request != difficultyAudioRequest || generation != audio.LoadGeneration || !FruitsAtelier.App.Media.MediaFileVersion.SamePath(path, View.Document.AudioPath)) return;
                audio.Seek(position); PollAudio();
            });
        };
        View.RequestSave = () =>
        {
            RunFile(() => { View.SaveProject(); return Task.CompletedTask; });
        };
        View.RequestRecoverySave = () => _ = SaveRecoveryCopy();
        editor.RecoveryRendererFailed = ShowNativeRecovery;
        View.RequestExport = View.ShowWorkspaceExport;
        ConfigureLibrary(initialPath is null && !smokeCheck, smokeCheck);
        View.RequestLoadSkin = () => RunFile(async () =>
        {
            View.CancelInteraction(); var path = await Pick(L.Get("files.skin"), ["*.osk"]);
            if (path is not null) View.ImportSkin(path);
        });
        View.RequestPausePlayback = () =>
        {
            playbackRequest++; setupPlayRequested = false;
            try { audio.Pause(); }
            finally { setupAudio?.Pause(); }
        };
        View.RequestRecordingPlay = time => { audio.Seek(time); audio.Play(); };
        View.RequestTogglePlayback = TogglePlayback;
        View.RequestPlaybackSpeed = speed => { View.ResetHitsounds(); audio.SetPlaybackSpeed(speed, View.PlaybackAdjustPitch); View.StartHitsounds(audio.State.PositionMs); PollAudio(); };
        audio.SetPlaybackSpeed(View.PlaybackSpeed, View.PlaybackAdjustPitch);
        View.RequestSeek = time => { audio.Seek(time); PollAudio(); };
        timer.Tick += (_, _) =>
        {
            try
            {
                if (!smokeCheck) libraryMusic.Update(View.LibraryMusicTrack);
                if (View.ErrorVisible)
                {
                    if (!errorUiPrepared)
                    {
                        errorUiPrepared = true;
                        editor.IsEnabled = true;
                        if (osuBrowser is { IsVisible: true }) osuBrowser.IsVisible = false;
                    }
                    return;
                }
                if (errorUiPrepared && busy) editor.IsEnabled = false;
                errorUiPrepared = false;
                PollAudio(); UpdateBrowserViewport();
            }
            catch (Exception error) { editor.ReportUiFailure(error); }
        };
        Opened += async (_, _) =>
        {
            try
            {
                if (View.StartupDialogVisible) ResizeForSetup(true);
                else if (!smokeCheck) RestoreWindowPreferences();
                lastWindowState = WindowState;
                if (!smokeCheck) View.RequestFullscreen(View.LibrarySettings.Fullscreen);
                fullscreenInitialized = true;
                DesktopPaths.Log($"Native window opened: {Bounds}, scaling={RenderScaling}");
                timer.Start(); editor.Focus();
                View.InitializeSkin();
                CompleteStartupFile();
                if (smokeCheck)
                {
                    try
                    {
                        await Task.Delay(700);
                        await SmokeCheck();
                        Program.SmokePassed = true;
                        DesktopPaths.Log("SMOKE PASS"); Console.WriteLine("SMOKE PASS");
                    }
                    catch (Exception ex) { DesktopPaths.Log("SMOKE FAIL " + ex); Console.Error.WriteLine(ex); }
                    allowClose = true; Close();
                }
            }
            catch (Exception error) { editor.ReportUiFailure(error); }
        };
        Closing += (_, e) =>
        {
            e.Cancel = !allowClose;
            editor.RunUi(() =>
            {
                if (allowClose) { if (!smokeCheck) SaveWindowPreferences(); return; }
                View.PrepareApplicationClose();
                View.CancelLibraryExitConfirmation();
                if (recoverySaveBusy) return;
                if (View.RecoveryActive)
                {
                    _ = recoveryClose.Request(async () =>
                    {
                        int answer = await Message(L.Get("recovery.title"), L.Get("recovery.closeHelp"), true);
                        return answer == 2 || answer == 1 && await SaveRecoveryCopy();
                    }, () => { allowClose = true; Close(); });
                    return;
                }
                if (View.AcknowledgementsVisible) { allowClose = true; e.Cancel = false; return; }
                if (!View.RecoveryActive) View.CancelFirstRunSetup();
                RunFile(async () => { if (await ConfirmDiscard()) { allowClose = true; Close(); } });
            });
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            View.StopRecording();
            View.StopTestplay();
            audio.Dispose();
            setupAudio?.Dispose();
            hitsounds.Dispose(); libraryAudition.Dispose(); libraryMusic.Dispose();
            if (osuBrowser is not null) { editorRoot.Children.Remove(osuBrowser); DesktopOsuBrowser.Close(); }
            View.StopMapsetVerifier(); View.CleanupFazOnExit(); View.SaveLibraryMemory(); View.ReleaseWaveform(); editor.Dispose();
        };
        Activated += (_, _) => editor.RunUi(() =>
        {
            View.SetTextInputFocus(editor.IsFocused);
            if (!View.ErrorVisible) { View.CheckFilesOnActivation(); View.RefreshOsuLinkSettings(refreshApplications: true); }
            editor.Refresh();
        });
        Deactivated += (_, _) => editor.RunUi(() =>
        {
            View.SetTextInputFocus(false);
            if (!View.RecoveryActive) View.CancelInteraction(preserveTestplay: true);
            editor.Refresh();
        });
    }
    private void UpdateTitle()
    {
        Title = View.WindowTitle;
        if (!View.ErrorVisible && busy) editor.IsEnabled = false;
    }
    private void CompleteStartupFile()
    {
        if (View.AcknowledgementsVisible || View.FirstRunSetupVisible || pendingStartupPath is null) return;
        string path = pendingStartupPath;
        pendingStartupPath = null;
        RunFile(() => OpenPath(path));
    }
    private void UpdateBrowserViewport()
    {
        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsLinux()) return;
#if LINUX_HOST
        if (Program.Arguments.Contains("--linux-browser-check")) return;
#endif
        var bounds = View.BrowserViewport;
        bool show = bounds.Width > 0 && bounds.Height > 0;
        if (!show)
        {
            if (osuBrowser is { IsVisible: true }) { osuBrowser.IsVisible = false; editor.Refresh(); }
            return;
        }
        if (osuBrowser is null)
        {
            osuBrowser = new DesktopOsuBrowser { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            View.RequestBrowserCommand = command => osuBrowser.Execute(command, View.BrowserUrl);
            osuBrowser.EditorLink = (link, page) => editor.RunUi(() =>
            {
                if (View.ErrorVisible) return;
                if (View.HandleBrowserEditorLink(link, page))
                {
                    Activate();
                    DesktopOsuBrowser.FocusEditor();
                    editor.Focus();
                }
                editor.Refresh();
            });
            editorRoot.Children.Add(osuBrowser);
        }
        float scale = View.UiScaleFactor;
        var margin = new Thickness(bounds.X * scale, bounds.Y * scale, 0, 0);
        bool moved = !osuBrowser.IsVisible || osuBrowser.Margin != margin
            || osuBrowser.Width != bounds.Width * scale || osuBrowser.Height != bounds.Height * scale;
        osuBrowser.Margin = margin;
        osuBrowser.Width = bounds.Width * scale; osuBrowser.Height = bounds.Height * scale;
        osuBrowser.IsVisible = true;
        if (moved) Dispatcher.UIThread.Post(editor.Refresh, DispatcherPriority.Background);
        if (View.BrowserUrl is { } url) osuBrowser.Open(url);
        if (View.UpdateBrowserState(osuBrowser.State)) editor.Refresh();
    }

    private void PollAudio()
    {
        PollOsuLinks();
        if (View.CanDropAudio && !View.StartupDialogVisible && Program.OpenFiles.TryDequeue(out var path))
        {
            Activate();
            RunFile(async () => { if (FadArchive.IsPackage(path) || await ConfirmDiscard()) await OpenPath(path); });
        }
        PollSetupAudio();
        var state = audio.State;
        if (!string.Equals(state.FilePath, View.Document.AudioPath, StringComparison.Ordinal))
        {
            _ = audio.LoadAsync(View.Document.AudioPath); state = audio.State;
        }
        View.UpdateTransport(state.PositionMs, state.DurationMs, state.CanPlay, state.IsPlaying, state.IsLoading, state.Error is null ? null : L.Reformat(state.Error), state.FilePath);
        if (editor.MediaNeedsRedraw || View.MediaNeedsRedraw || View.BrowserFeedbackNeedsRedraw || View.TimingFeedbackNeedsRedraw || View.OsuLinkNoticeNeedsRedraw || View.DiscussionNeedsRedraw || View.PatternSearchNeedsRedraw || View.MapsetVerifierNeedsRedraw || View.SynchronizationNeedsRedraw || View.ConversionNeedsRedraw || View.WaveformNeedsRedraw || View.TextCaretNeedsRedraw || View.LibraryVisible || View.WorkspaceSession is not null || View.SliderConversionBusy || View.SliderMultiplierValidationBusy || View.StarRatingsRefreshing || state.IsPlaying || state.IsLoading || View.AudioReady != lastReady || Math.Abs(state.PositionMs - lastPosition) > 0.1 || state.Error != lastError)
            editor.Refresh();
        lastReady = state.CanPlay; lastPosition = state.PositionMs; lastError = state.Error;
    }
    private bool lastReady;
    private double lastPosition;
    private string? lastError;
    private async void TogglePlayback()
    {
        if (busy) return;
        int request = ++playbackRequest;
        try
        {
            if (audio.State.IsPlaying) audio.Pause();
            else
            {
                var document = View.Document;
                var state = audio.State;
                View.StartHitsounds(state.PositionMs >= state.DurationMs - 1 ? 0 : state.PositionMs);
                // Keep keyboard focus while preparing audio; disabling the control exits testplay.
                await hitsounds.Preparation;
                if (request == playbackRequest && ReferenceEquals(document, View.Document)) audio.Play();
            }
            if (View.ErrorVisible) return;
            PollAudio(); editor.Refresh();
        }
        catch (Exception error)
        {
            editor.ReportUiFailure(error);
        }
    }

    private async void RunFile(Func<Task> operation)
    {
        if (busy) return;
        busy = true;
        try { editor.IsEnabled = false; await operation(); }
        catch (Exception error)
        {
            editor.RunUi(() => { DesktopPaths.Log(error.ToString()); View.SetNotice(L.Get("files.failed", L.Localized(error.Message))); View.ShowError(L.Reformat(error.Message)); });
        }
        finally { busy = false; editor.RunUi(() => { editor.IsEnabled = true; editor.Refresh(); editor.Focus(); }); }
    }
    private async Task<bool> ConfirmDiscard()
    {
        if (View.RecoveryActive)
        {
            int recoveryAnswer = await Message(L.Get("recovery.title"), L.Get("recovery.closeHelp"), true);
            return recoveryAnswer == 2 || recoveryAnswer == 1 && await SaveRecoveryCopy();
        }
        if (View.PatternEditingActive || View.HasRetainedPatternProject)
        {
            if (!await View.ResolvePatternSessionsBeforeLeavingAsync()) return false;
            return await ConfirmDiscard();
        }
        bool leavingMultiview = View.MultiviewVisible;
        var resolved = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (View.ResolveMultiviewBeforeLeaving(() => resolved.TrySetResult(true), () => resolved.TrySetResult(false)))
        {
            editor.Refresh();
            if (!await resolved.Task) return false;
        }
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (View.WaitForSynchronization(result => ready.SetResult(result)))
        {
            editor.Refresh();
            if (!await ready.Task) return false;
            if (View.MultiviewVisible) return await ConfirmDiscard();
        }
        if (View.ErrorVisible || !View.PrepareFileOperation()) return false;
        if (!View.NeedsExitConfirmation(leavingMultiview)) return true;
        int answer = await Message(L.Get("app.name"), L.Get("window.confirmDiscard"), true);
        if (View.ErrorVisible) return false;
        return answer == 2 || answer == 1 && await Save();
    }
    private async Task<int> Message(string title, string text, bool confirm = false)
    {
        var dialog = new Window { Title = title, Width = 500, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        void Button(string key, int result) { var button = new Button { Content = L.Get(key) }; button.Click += (_, _) => dialog.Close(result); buttons.Children.Add(button); }
        if (confirm) { Button("mac.save", 1); Button("mac.discard", 2); Button("mac.cancel", 0); }
        else Button("mac.ok", 0);
        dialog.Content = new StackPanel { Margin = new Thickness(24), Spacing = 20, Children = { new TextBlock { Text = text, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxHeight = 400 }, buttons } };
        return await dialog.ShowDialog<int>(this);
    }
    private async Task<string?> Pick(string title, string[] patterns, string? directory = null)
    {
        var folder = directory is null ? null : await StorageProvider.TryGetFolderFromPathAsync(directory);
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = title, AllowMultiple = false, SuggestedStartLocation = folder, FileTypeFilter = [new FilePickerFileType(title) { Patterns = patterns }] });
        return View.ErrorVisible ? null : files.FirstOrDefault()?.TryGetLocalPath();
    }
    private async Task<string?> SavePicker(string title, string extension, string filename)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = title, SuggestedFileName = filename, DefaultExtension = extension, ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(title) { Patterns = ["*." + extension] }] });
        return file?.TryGetLocalPath();
    }
    private async Task OpenPath(string path)
    {
        if (View.ErrorVisible) return;
        if (FadArchive.IsPackage(path)) { View.BeginFadImport(path); return; }
        if (FazArchive.IsPackage(path))
        {
            View.BeginFazOpen(path, () => RunFile(async () => { projectPath = null; await audio.LoadAsync(View.Document.AudioPath); PollAudio(); }));
            return;
        }
        if (Path.GetFileName(path).Equals(WorkspaceProject.ManifestName, StringComparison.OrdinalIgnoreCase))
        {
            View.LoadWorkspace(WorkspaceProject.Open(Path.GetDirectoryName(path)!));
            await audio.LoadAsync(View.Document.AudioPath); PollAudio(); return;
        }
        if (Path.GetExtension(path).Equals(".catchdiff", StringComparison.OrdinalIgnoreCase))
        {
            View.LoadWorkspace(WorkspaceProject.Open(Path.GetDirectoryName(path)!));
            await audio.LoadAsync(View.Document.AudioPath); PollAudio(); return;
        }
        var session = await Task.Run(() => LibraryOperations.ImportPath(path, View.LibrarySettings));
        if (View.ErrorVisible) return;
        View.LoadWorkspace(session);
        View.RefreshLibrary();
        projectPath = Path.GetExtension(path).Equals(".catchproj", StringComparison.OrdinalIgnoreCase) ? path : null;
        await audio.LoadAsync(View.Document.AudioPath);
        PollAudio();
    }

    private bool recoverySaveBusy;
    private TextBlock? nativeRecoveryNotice;
    private async Task<bool> SaveRecoveryCopy()
    {
        if (recoverySaveBusy) return false;
        recoverySaveBusy = true;
        try
        {
            var path = await SavePicker(L.Get("recovery.save"), "catchproj", "recovery.catchproj");
            if (path is null) return false;
            string[] paths = View.SaveRecoveryCopy(path);
            editor.RunUi(() => { if (nativeRecoveryNotice is not null) nativeRecoveryNotice.Text = L.Get("recovery.saved", string.Join("\n", paths)); });
            return true;
        }
        catch (Exception error)
        {
            editor.RunUi(() =>
            {
                DesktopPaths.Log(error.ToString()); View.RecoverySaveFailed(error.Message);
                if (nativeRecoveryNotice is not null) nativeRecoveryNotice.Text = L.Get("recovery.failed", DesktopUiBoundary.Preview(error.Message));
            });
            return false;
        }
        finally { recoverySaveBusy = false; editor.Refresh(); }
    }

    private StackPanel? nativeRecovery;
    private void ShowNativeRecovery(Exception error)
    {
        if (nativeRecovery is not null) return;
        var panel = new StackPanel { Margin = new Thickness(32), Spacing = 16,
            Background = Avalonia.Media.Brushes.DarkSlateGray };
        panel.Children.Add(new TextBlock { Text = L.Get("recovery.title"), FontSize = 22 });
        panel.Children.Add(new TextBlock { Text = L.Get("recovery.help") + "\n" + DesktopUiBoundary.Preview(error.Message),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxHeight = 300 });
        var save = new Button { Content = L.Get("recovery.save") };
        save.Click += (_, _) => _ = SaveRecoveryCopy();
        var retry = new Button { Content = L.Get("testplay.retry") };
        retry.Click += (_, _) => editor.RunUi(() =>
        {
            if (recoverySaveBusy) return;
            editorRoot.Children.Remove(panel); nativeRecovery = null; nativeRecoveryNotice = null;
            editor.IsVisible = true; View.RetryRender(); editor.Refresh(); editor.Focus();
        });
        nativeRecoveryNotice = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        panel.Children.Add(save); panel.Children.Add(retry); panel.Children.Add(nativeRecoveryNotice);
        editorRoot.Children.Add(panel); nativeRecovery = panel; editor.IsVisible = false;
    }

    private Task<bool> Save()
    {
        var completion = new TaskCompletionSource<bool>();
        if (!View.BeginWorkspaceSave(saved => completion.SetResult(saved))) completion.SetResult(false);
        editor.Refresh();
        return completion.Task;
    }

    private static string SafeName(string name) => string.IsNullOrWhiteSpace(name) ? L.Get("files.untitled") : new string(name.Where(c => !Path.GetInvalidFileNameChars().Contains(c) && c != ':').Take(100).ToArray());
    private async Task SmokeCheck()
    {
#if LINUX_HOST
        if (Program.Arguments.Contains("--linux-input-check")) { await LinuxInputCheck(); return; }
        if (Program.Arguments.Contains("--linux-package-check")) { await LinuxPackageCheck(); return; }
        if (Program.Arguments.Contains("--linux-browser-check")) { await LinuxBrowserCheck(); return; }
#endif
        if (Program.Arguments.Contains("--library-exit-check"))
        {
            View.ShowLibrary();
            var close = View.RequestClose;
            int requested = 0;
            View.RequestClose = () => requested++;
            try
            {
                foreach (string language in new[] { "en", "zh-CN" })
                {
                    FruitsAtelier.Localization.Strings.SetLanguage(language);
                    View.KeyDown(27, false, false);
                    if (!View.DiscardConfirmationVisible || requested != 0)
                        throw new InvalidOperationException("Library Esc must ask before closing.");
                    editor.Refresh();
                    await Task.Delay(100);
                    string output = Path.Combine(DesktopPaths.Artifacts, DesktopPaths.CheckFolder, "library-exit");
                    Directory.CreateDirectory(output);
                    using var capture = new RenderTargetBitmap(new PixelSize((int)editor.Bounds.Width, (int)editor.Bounds.Height), new Vector(96, 96));
                    capture.Render(editor); capture.Save(Path.Combine(output, language + ".png"));
                    View.KeyDown(27, false, false);
                    if (View.DiscardConfirmationVisible || requested != 0)
                        throw new InvalidOperationException("Library Esc must cancel the confirmation.");
                }
            }
            finally { View.RequestClose = close; }
            return;
        }
        if (Program.Arguments.Contains("--host-check") || Program.Arguments.Contains("--mac-host-check")) { await HostRenderCheck(); return; }
        View.LoadDocument(DemoMap.Create()); View.CloseLibrary(); editor.Refresh();
        string folder = Path.Combine(DesktopPaths.Artifacts, DesktopPaths.CheckFolder); Directory.CreateDirectory(folder);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)editor.Bounds.Width, (int)editor.Bounds.Height), new Vector(96, 96));
        bitmap.Render(editor); bitmap.Save(Path.Combine(folder, "editor.png"));
        using (var cache = new ImageCache())
        {
            var originalImage = (WriteableBitmap)cache.Get(Path.Combine(folder, "editor.png"), 0xFFFFFF)!;
            var tintedImage = (WriteableBitmap)cache.Get(Path.Combine(folder, "editor.png"), 0x804020)!;
            using var originalPixels = originalImage.Lock();
            using var tintedPixels = tintedImage.Lock();
            for (int channel = 0; channel < 4; channel++)
            {
                int factor = new[] { 32, 64, 128, 255 }[channel];
                int expected = System.Runtime.InteropServices.Marshal.ReadByte(originalPixels.Address, channel) * factor / 255;
                if (System.Runtime.InteropServices.Marshal.ReadByte(tintedPixels.Address, channel) != expected)
                    throw new InvalidOperationException("PNG tint or alpha changed unexpectedly");
            }
        }
        int original = View.Document.Fruits.Count;
        View.KeyDown(70, false, false);
        var bounds = View.PlayfieldBounds;
        // The demo already has a fruit on every 250 ms beat. Use the free subdivision.
        float placementY = View.CanvasPlotBounds.Bottom - (float)((125 - View.ViewStartMs) * View.PixelsPerMs);
        View.PointerDown(bounds.Right - 10, placementY, 0, false, false);
        View.PointerUp(bounds.Right - 10, placementY, 0);
        if (View.Document.Fruits.Count != original + 1 || !View.Document.Fruits.Any(f => Math.Abs(f.TimeMs - 125) < 1))
            throw new InvalidOperationException("Fruit placement failed");
        View.KeyDown(90, true, false);
        if (View.Document.Fruits.Count != original) throw new InvalidOperationException("Undo failed");
        ProjectSerializer.WriteFile(View.Document, Path.Combine(folder, "smoke.catchproj"));
        var restored = ProjectSerializer.ReadFile(Path.Combine(folder, "smoke.catchproj"));
        if (!View.Document.ContentEquals(restored)) throw new InvalidOperationException("Project round-trip failed");
        View.AddDifficulty();
        ProjectSerializer.WriteFile(View.CaptureProject(), Path.Combine(folder, "multi.catchproj"));
        View.LoadProject(ProjectSerializer.ReadProjectFile(Path.Combine(folder, "multi.catchproj")));
        if (View.DifficultyCount != 2 || !View.SwitchDifficulty(1) || View.Document.Fruits.Count != 0)
            throw new InvalidOperationException("Multi-difficulty project round-trip failed");
        var tabPreview = View.CaptureProject();
        tabPreview.Difficulties[0].Name = "Rain";
        tabPreview.Difficulties[1].Name = "Cup";
        foreach (int interval in new[] { 300, 150 })
        {
            var fixture = new MapDocument { Name = tabPreview.Name, IsDemo = false };
            for (int index = 0; index < 80; index++)
                fixture.Fruits.Add(new Fruit { TimeMs = 1000 + index * interval, X = index % 2 == 0 ? 90 : 422 });
            tabPreview.Difficulties.Add(new ProjectDifficulty { Name = interval == 300 ? "Platter" : "A very long difficulty name", Document = fixture });
        }
        View.LoadProject(tabPreview);
        editor.Refresh();
        using (var multi = new RenderTargetBitmap(new PixelSize((int)editor.Bounds.Width, (int)editor.Bounds.Height), new Vector(96, 96)))
        {
            multi.Render(editor);
            View.SwitchDifficulty(2);
            editor.Refresh();
            multi.Render(editor); multi.Save(Path.Combine(folder, "project-difficulties.png"));
            View.PointerDown(700, 500, 0, false, false);
        }
        L.SetLanguage("en");
        editor.Refresh();
        using var english = new RenderTargetBitmap(new PixelSize((int)editor.Bounds.Width, (int)editor.Bounds.Height), new Vector(96, 96));
        english.Render(editor); english.Save(Path.Combine(folder, "editor-en.png"));
        Width = 980;
        await Task.Delay(150);
        editor.Refresh();
        using var narrow = new RenderTargetBitmap(new PixelSize((int)editor.Bounds.Width, (int)editor.Bounds.Height), new Vector(96, 96));
        narrow.Render(editor); narrow.Save(Path.Combine(folder, "project-tabs-narrow.png"));
        L.SetLanguage("zh-CN");
        await WorkspaceSmoke(folder);
        await SliderConversionSmoke(folder);
        await SliderModesSmoke(folder);
    }
}
