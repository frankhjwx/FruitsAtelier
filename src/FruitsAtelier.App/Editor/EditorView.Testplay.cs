using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using FruitsAtelier.App.Skinning;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private CatchTestplaySession? testplay;
    private readonly HashSet<int> heldEditorKeys = [];
    private CatchTestplayFrame? testplayFrame;
    internal CatchTestplayFrame? DisplayedTestplayFrame => testplayFrame;
    private IDisposable? testplayDriver;
    private bool testplayEscapeConsumed;
    private bool testplayTabHeld;
    private bool testplaySpeedHeld;
    private bool testplayPauseHeld;
    private bool testplayQuickPaused;
    private bool testplayRetryHeld;
    private const double TestplayQuickRetryHoldMs = 300;
    private double? testplayQuickRetryAt;
    private bool testplayQuickRetryHeld;
    private bool testplayRestarting;
    private bool testplayBookmarkHeld;
    private string? testplayAutoNotice;
    private double testplayAutoNoticeAt;
    public bool TestplayPaused => testplay?.Paused ?? false;
    public bool TestplayAutoplay => testplay?.Autoplay ?? false;
    private double TestplayRealtime => timeProvider.GetTimestamp() * 1000d / timeProvider.TimestampFrequency;
    private double testplayStart;
    private readonly Dictionary<Guid, double> testplayApproachRates = [];
    public double TestplayApproachRate => testplayApproachRates.GetValueOrDefault(difficulties[activeDifficulty].Id, PreviewApproachRate);
    private double testplayReturnPosition;
    private bool testplayWithAudio;
    private double transportSampleAt, transportSamplePosition, transportSampleLeadMs;
    public bool IsTestplaying => testplay is not null;
    public int TestplayCombo => testplay?.Combo ?? 0;
    public double TestplayCatcherX => testplay?.X ?? 256;
    public Rect TestplayButtonBounds { get; private set; }
    public Action? RequestPausePlayback { get; set; }
    public Func<CatchTestplaySession, IDisposable>? RequestRunTestplay { get; set; }

    internal Func<bool>? RequestBeginLiveOutput { get; set; }
    internal Action<Hitsound>? RequestLiveHitsound { get; set; }
    internal Action? RequestEndLiveOutput { get; set; }
    internal TestplayLatencyMode ActiveTestplayLatency { get; private set; }

    public void StartTestplay()
    {
        bool mediaCanDefer = mediaOpening && libraryOpenTask is null && !AudioProjectCreating && workspaceSaveTask is null && syncCommitTask is null;
        if (RecordingVisible || IsTestplaying || !HasEditorProject || LibraryVisible || ExportVisible || ErrorVisible ||
            ContentConfirmationVisible || SynchronizationBlocksInput && !mediaCanDefer || SliderDialogVisible || (RotationVisible || TimeJumpVisible) || BananaEditVisible || StreamDialogVisible || MergeDialogVisible || VolumeDialogVisible || ComboDialogVisible || DistanceSnapDialogVisible || IsEditingText ||
            drag != DragKind.None || draftTrack != Guid.Empty || draftBanana != Guid.Empty || AudioLoading) return;
        EnsureConversion();
        if (deferredConversion)
        {
            deferredTestplay = true;
            return;
        }
        if (!conversion!.Success) return;
        if (DeferMediaPlayback(true)) return;
        if (IsLazerEditing && !AudioPlaying && TestplayRealtime < lazerSeekStarted + 300)
            SeekTo(LazerPresentationTime);
        testplayReturnPosition = playhead;
        testplayStart = Math.Max(0, playhead - LibrarySettings.TestplayStartupDelaySeconds * 1000d);
        if (testplayStart == 0 && PreviewObjects().FirstOrDefault() is { } first)
        {
            double lead = Math.Max(2000, LibrarySettings.TestplayStartupDelaySeconds * 1000d);
            if (double.TryParse(OsuBeatmapReader.Setting(Document, "General", "AudioLeadIn"),
                System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out double specified)
                && double.IsFinite(specified)) lead = Math.Max(lead, specified);
            if (first.TimeMs < lead) testplayStart = Math.Min(testplayStart, first.TimeMs - lead);
        }
        var session = new CatchTestplay(PreviewObjects(), PreviewCircleSize, testplayStart);
        if (session.Finished || AudioReady && playhead >= AudioDurationMs)
        { StatusMessage = L.Get("testplay.noNotes"); return; }
        menu = -1; contextItems.Clear(); languageMenuOpen = false;
        testplayTabHeld = false;
        testplaySpeedHeld = false;
        testplayPauseHeld = false;
        testplayQuickPaused = false;
        testplayRetryHeld = false;
        testplayQuickRetryAt = null;
        testplayQuickRetryHeld = false;
        testplayBookmarkHeld = false;
        testplayAutoNotice = null;
        testplayResumeAt = null;
        testplayMenuSelection = 0;
        ResetTestplayPointer();
        testplayGameplayStart = PreviewObjects().FirstOrDefault()?.TimeMs - 2000 ?? 0;
        backgroundDimFrom = backgroundDimTarget = Math.Max(0, LibrarySettings.BackgroundDim / 100f - (testplayStart < testplayGameplayStart ? .3f : 0));
        PrepareTestplayMenuSounds();
        testplayWithAudio = AudioReady;
        ResetHitsounds();
        bool restartAudio = AudioReady && AudioPlaying
            && (testplayStart < testplayReturnPosition || PlaybackSpeed != ConfiguredTestplaySpeed);
        if (restartAudio)
        {
            if (RequestPausePlayback is not null) RequestPausePlayback();
            else RequestTogglePlayback?.Invoke();
        }
        SetPlaybackSpeed(ConfiguredTestplaySpeed);
        playhead = testplayStart;
        FollowPlayhead();
        BeginTestplay(session, audioAlreadyPlaying: AudioPlaying && !restartAudio);
    }

    private void BeginTestplay(CatchTestplay session, bool audioAlreadyPlaying, bool startPaused = false)
    {
        flashlightTime = double.NaN;
        storyboardTestplay = storyboardTemplate?.Fork(testplayStart);
        storyboardTriggerVersion = -1; storyboardFrameTime = double.NaN;
        storyboardSamplePosition = testplayStart - .001; storyboardSamplesThrough = null;
        comboCurrent = comboPrevious = 0; comboChangedAt = double.NegativeInfinity;
        var resolver = new HitsoundResolver(Document, PreviewObjects(), HitsoundSkinFolders);
        var spinnerEnds = SpinnerHitsounds.Events(Document).Where(o => o.TimeMs >= testplayStart).ToArray();
        int nextSpinnerEnd = 0;
        var sounds = PreviewObjects().Concat(spinnerEnds).ToDictionary(item => (item.SourceId, item.EventIndex), resolver.Resolve);
        foreach (var sound in sounds.Values.SelectMany(s => s).Distinct()) RequestPrepareHitsound?.Invoke(sound);
        ActiveTestplayLatency = OperatingSystem.IsWindows() ? LibrarySettings.TestplayLatency : TestplayLatencyMode.Compatibility;
        if (ActiveTestplayLatency != TestplayLatencyMode.Compatibility && AudioReady &&
            (RequestLiveHitsound is null || RequestBeginLiveOutput?.Invoke() != true))
            ActiveTestplayLatency = TestplayLatencyMode.Compatibility;
        bool live = ActiveTestplayLatency != TestplayLatencyMode.Compatibility && AudioReady;
        var playSound = live ? RequestLiveHitsound : RequestHitsound;
        var scheduleSound = !live && OperatingSystem.IsWindows() && AudioReady ? RequestScheduleHitsound : null;
        double? lastBananaTime = null;
        double now = TestplayRealtime;
        double clockStart = audioAlreadyPlaying ? Math.Min(AudioDurationMs,
            transportSamplePosition + Math.Max(0, now - transportSampleAt) * PlaybackSpeed
            + (live ? 0 : CatchTestplaySession.LiveHitsoundLead(transportSampleLeadMs, PlaybackSpeed))) : testplayStart;
        var clock = new CatchTestplayClock(clockStart, PlaybackSpeed, now, startPaused || AudioReady && !audioAlreadyPlaying);
        if (AudioReady) clock.Synchronize(clockStart, now, now);
        testplay = new(session, clock, testplayStart, AudioReady, audioAlreadyPlaying, LibrarySettings.TestplayLeftKey,
            LibrarySettings.TestplayRightKey, LibrarySettings.TestplayDashKey, timeProvider, PreviewCircleSize, previewComboEnds,
            item =>
            {
                if (!ShouldPlayCatchHitsound(item, ref lastBananaTime)) return;
                foreach (var sound in sounds[(item.SourceId, item.EventIndex)])
                {
                    if (scheduleSound is not null) scheduleSound(sound, item.TimeMs);
                    else playSound?.Invoke(sound);
                }
            }, judged: (item, hit) => storyboardTestplay?.Judge(item, hit), advanced: time =>
            {
                storyboardTestplay?.Advance(time);
                while (nextSpinnerEnd < spinnerEnds.Length && spinnerEnds[nextSpinnerEnd].TimeMs <= time)
                {
                    var end = spinnerEnds[nextSpinnerEnd++];
                    foreach (var sound in sounds[(end.SourceId, end.EventIndex)])
                    {
                        if (scheduleSound is not null) scheduleSound(sound, end.TimeMs);
                        else playSound?.Invoke(sound);
                    }
                }
            }) { UseDeviceTime = live };
        if (startPaused) testplay.TogglePause();
        ConfigureTestplayShortcuts(testplay);
        if (RequestRunTestplay is null)
            foreach (int key in testplay.HasChordBindings ? shortcutPhysicalKeys : heldEditorKeys) testplay.SetKey(key, true);
        testplayFrame = testplay.Capture();
        if (AudioReady && !audioAlreadyPlaying)
        {
            RequestSeek?.Invoke(testplayStart);
            if (!startPaused) RequestTogglePlayback?.Invoke();
        }
        try { if (testplay is not null) testplayDriver = RequestRunTestplay?.Invoke(testplay); }
        catch { StopTestplay(); throw; }
    }

    public void StopTestplay(bool atCurrentPosition = false)
    {
        if (!IsTestplaying) return;
        FinishBackgroundDimDrag();
        bool wasPaused = TestplayPaused;
        testplayQuickRetryAt = null;
        SetTestplayPauseLoop(false);
        double returnTime = atCurrentPosition && testplay is not null ? testplay.TransportPosition : testplayReturnPosition;
        testplay?.Cancel();
        testplayDriver?.Dispose(); testplayDriver = null;
        RequestEndLiveOutput?.Invoke();
        ActiveTestplayLatency = TestplayLatencyMode.Compatibility;
        testplay = null; testplayFrame = null; storyboardTestplay = null; storyboardTriggerVersion = -1; storyboardFrameTime = double.NaN;
        testplayQuickRetryHeld = false;
        testplayResumeAt = null;
        testplayAutoNotice = null;
        testplayQuickPaused = false;
        testplayBookmarkHeld = false;
        if (testplayWithAudio && !wasPaused)
        {
            if (RequestPausePlayback is not null) RequestPausePlayback();
            else if (AudioPlaying) RequestTogglePlayback?.Invoke();
        }
        SetPlaybackSpeed(1);
        SeekTo(returnTime);
        StatusMessage = L.Get("testplay.returned");
    }

    private void ToggleTestplayPause(bool quick = false)
    {
        if (testplay is null) return;
        if (TestplayPaused && (quick || testplayQuickPaused))
        {
            testplayResumeAt = null;
            testplayQuickPaused = false;
            FadeTestplayMenu(0);
            CompleteTestplayPauseToggle();
            return;
        }
        if (testplayResumeAt is not null) { testplayResumeAt = null; FadeTestplayMenu(1); SetTestplayPauseLoop(true); return; }
        if (TestplayPaused)
        {
            BeginTestplayResume();
            return;
        }
        testplayQuickPaused = quick;
        CompleteTestplayPauseToggle();
    }

    private void BeginTestplayResume()
    {
        FadeTestplayMenu(0);
        testplayResumeAt = TestplayRealtime + TestplayMenuFadeMs;
        SetTestplayPauseLoop(false);
    }

    private void CompleteTestplayPauseToggle()
    {
        if (testplay is null) return;
        double time = testplay.TogglePause();
        ResetHitsounds();
        if (TestplayPaused && !testplayQuickPaused) FadeTestplayMenu(1, opening: true);
        ResetTestplayPointer();
        testplayMenuSelection = 0;
        testplayKeyboardSelection = false;
        if (testplayWithAudio)
        {
            if (testplay.Paused)
            {
                if (RequestPausePlayback is not null) RequestPausePlayback();
                else if (AudioPlaying) RequestTogglePlayback?.Invoke();
            }
            else { RequestSeek?.Invoke(time); RequestTogglePlayback?.Invoke(); }
        }
        SetTestplayPauseLoop(TestplayPauseMenuVisible);
        if (TestplayPauseMenuVisible) PlayTestplayMenuSound("menuhit");
        AdvanceTestplay();
    }

    private void AdvanceTestplay()
    {
        if (testplay is null || testplayRestarting) return;
        if (testplayQuickRetryAt is double retryAt && TestplayRealtime >= retryAt)
        {
            testplayQuickRetryAt = null;
            RestartTestplay();
            PlayTestplayMenuSound("pause-retry-click");
            return;
        }
        if (testplayResumeAt is double resume && TestplayRealtime >= resume)
        {
            testplayResumeAt = null;
            CompleteTestplayPauseToggle();
            if (testplay is null) return;
        }
        if (testplayDriver is null) testplay.Tick();
        bool wasAutoplay = testplayFrame?.Autoplay ?? false;
        testplayFrame = testplay.Capture();
        if (wasAutoplay != testplayFrame.Autoplay)
        {
            testplayAutoNotice = L.Get(testplayFrame.Autoplay ? "testplay.autoplayEntered" : "testplay.autoplayExited");
            testplayAutoNoticeAt = TestplayRealtime;
        }
        playhead = testplayFrame.TimeMs;
        UpdateStoryboardSamples(playhead, !testplay.Paused);
        UpdateBackgroundDim();
        foreach (var change in testplayFrame.ComboChanges)
        {
            var item = change.Object;
            comboBreakAlpha = ComboOpacity(item.TimeMs);
            comboPrevious = comboCurrent; comboCurrent = change.Combo; comboChangedAt = item.TimeMs;
            comboColour = ObjectColour(item);
        }
        if (testplayFrame.Ended)
        {
            var error = testplayFrame.Error;
            StopTestplay();
            if (error is not null) ShowError(L.Get("window.operationFailed", error.Message));
        }
    }

    public void KeyUp(int virtualKey)
    {
        ReleaseShortcut(virtualKey);
        ReleaseShortcutState(virtualKey);
        if (testplayDriver is null) testplay?.SetKey(virtualKey, false);
        if (!ErrorVisible && IsTestplaying && testplayDriver is null) AdvanceTestplay();
    }
    private void ReleaseShortcutState(int virtualKey)
    {
        heldEditorKeys.Remove(virtualKey);
        osuToggleKeys.Remove(virtualKey);
        if (virtualKey == 123) screenshotHeld = false;
        if (virtualKey == 119) audioDiagnosticMarkerHeld = false;
        if (virtualKey == 13) fullscreenShortcutHeld = false;
        if (virtualKey == 84) timingTapHeld = false;
        if (virtualKey == 'F') hitsoundingHighlightHeld = false;
        ReleaseVolumeShortcut(virtualKey);
        if (virtualKey is 17 or 162 or 163) SetDrawingControlKey(false);
        if (virtualKey == 27) testplayEscapeConsumed = false;
        if (virtualKey == 9) testplayTabHeld = false;
        if (virtualKey == 114) testplaySpeedHeld = false;
        if (virtualKey == 80) testplayPauseHeld = false;
        if (virtualKey == 82) testplayRetryHeld = false;
        if (virtualKey == 192) CancelTestplayQuickRetry();
        if (virtualKey == 66) testplayBookmarkHeld = false;
    }

    private void DrawTestplay(ICanvas c)
    {
        c.Fill(new(0, 0, width, height), Background);
        DrawBeatmapBackground(c, new(0, 0, width, height), CurrentBackgroundDim);
        float stageHeight = Math.Max(1, Math.Min(height, width * .75f));
        var stage = new Rect((width - stageHeight * 4 / 3) / 2, (height - stageHeight) / 2,
            stageHeight * 4 / 3, stageHeight);
        c.Clip(stage);
        float fieldWidth = stage.Width * .8f, left = stage.X + stage.Width * .1f;
        float catchY = stage.Y + stage.Height * .15f + 340 * fieldWidth / 512;
        double speed = CatchScrollTiming.PixelsPerMs(TestplayApproachRate, fieldWidth);
        double ahead = (catchY - stage.Y + CatchSize.FruitDiameter(PreviewCircleSize) * fieldWidth / 512) / speed;
        var frame = testplayFrame!;
        for (int i = frame.JudgedCount; i < previewObjects.Count && previewObjects[i].TimeMs <= playhead + ahead; i++)
        {
            var item = previewObjects[i];
            DrawCatchObject(c, item, left + (float)item.X * fieldWidth / 512,
                catchY - (float)((item.TimeMs - playhead) * speed), fieldWidth, opacity: HiddenMod ? CatchModRules.HiddenOpacity(item.TimeMs - playhead, TestplayApproachRate) : 1, circleSize: PreviewCircleSize, hyperStarts: previewHyperdash, animated: true, approachRate: TestplayApproachRate);
        }
        foreach (var item in frame.MissedObjects)
            DrawCatchObject(c, item, left + (float)item.X * fieldWidth / 512,
                catchY + (float)((playhead - item.TimeMs) * speed), fieldWidth,
                HiddenMod ? 0 : (float)Math.Clamp(1 - (playhead - item.TimeMs) / CatchTestplay.MissLifetimeMs, 0, 1),
                circleSize: PreviewCircleSize, hyperStarts: previewHyperdash, animated: true, approachRate: TestplayApproachRate);
        float x = left + (float)frame.X * fieldWidth / 512;
        uint tint = frame.HyperDashing ? HyperDashColour : 0xFFFFFF;
        foreach (var trail in frame.Trails)
            DrawCatcherTrail(c, trail, left, fieldWidth, catchY);
        if (!HiddenMod && LibrarySettings.ShowTestplayFruitStack) DrawCaughtPlate(c, frame.Plate, left, fieldWidth, catchY);
        DrawCatcherBody(c, x, catchY, fieldWidth, tint, 1, false, frame.FacingLeft);
        if (frame.Dashing) DrawCatcherBody(c, x, catchY, fieldWidth, 0xFFFFFF, .65f, true, frame.FacingLeft, brighten: true);
        DrawCatchLighting(c, frame.Lighting, playhead, x, fieldWidth, catchY, PreviewCircleSize);
        if (LibrarySettings.ShowTestplayCombo) DrawTestplayCombo(c, x, catchY - 175 * fieldWidth / 512, fieldWidth / 512);
        c.Unclip();
        DrawStoryboardOverlay(c, new(0, 0, width, height), CurrentBackgroundDim);
        if (FlashlightMod) DrawCatchFlashlight(c, new(0, 0, width, height), x, catchY, fieldWidth, frame.Combo, playhead, true);
        DrawTestplayModIcons(c, stage);
        DrawTestplayInformation(c, frame);
        if (testplayAutoNotice is { } notice)
        {
            double age = TestplayRealtime - testplayAutoNoticeAt;
            float opacity = (float)Math.Clamp(Math.Min(age / 180, (1300 - age) / 300), 0, 1);
            if (opacity > 0)
            {
                var bar = new Rect(0, height / 2f - 30, width, 60);
                c.Fill(bar, 0, opacity: .72f * opacity);
                c.TextOpacity(notice, width / 2f - c.MeasureText(notice, 20) / 2, bar.Y + 18,
                    20, 0xE6F2FF, stage.Width, true, opacity);
            }
        }
        DrawTestplayOverlays(c);
        DrawVolumePopover(c);
        DrawTestplayCursor(c);
        if (testplayQuickRetryAt is double retryAt)
            c.Fill(new(0, 0, width, height), 0,
                opacity: (float)Math.Clamp(1 - (retryAt - TestplayRealtime) / TestplayQuickRetryHoldMs, 0, 1));
    }

    private void DrawTestplayInformation(ICanvas c, CatchTestplayFrame frame)
    {
        float y = 12;
        void Row(string text, uint colour = 0xD6E5B5)
        {
            c.Text(text, 12, y, 13, colour, Math.Max(100, width - 24));
            y += 16;
        }
        long milliseconds = (long)Math.Abs(playhead);
        string current = $"{(playhead < 0 ? "-" : "")}{milliseconds / 60000:00}:{milliseconds / 1000 % 60:00}:{milliseconds % 1000:000}";
        Row(L.Get("testplay.current", current), 0xFFFFFF);
        y += 8;
        Row(L.Get("testplay.hit300", frame.Hit300), 0xFFFFFF);
        Row(L.Get("testplay.hit100", frame.Hit100), 0xFFFFFF);
        Row(L.Get("testplay.hit50", frame.Hit50), 0xFFFFFF);
        Row(L.Get("testplay.misses", frame.Misses), 0xFFFFFF);
        y += 16;
        var session = difficulties[activeDifficulty];
        double? stars = previewMod switch { 1 => session.EasyStars, 2 => session.HardRockStars, _ => session.Stars };
        if (stars is double rating) Row(L.Get("testplay.stars", rating));
        Row(L.Get("testplay.drainTime", previewDrainTime));
        Row(L.Get("testplay.maximumCombo", previewMaximumCombo));
        Row(L.Get("testplay.maximumDroplets", previewMaximumDroplets));
        Row(L.Get("testplay.approachRate", TestplayApproachRate),
            Math.Abs(TestplayApproachRate - PreviewApproachRate) > .000001 ? 0xFFAA55u : 0xFFFFFFu);
        y += 16;
        string[] hints = ["testplay.hintAutoplay", "testplay.hintBookmark", "testplay.hintPause", "testplay.hintQuickExit", "testplay.hintCurrentExit", "testplay.hintSpeed", "testplay.hintApproachRate"];
        foreach (string hint in hints) Row(L.Get(hint));
    }

    // ppy/osu 48c4800e: LegacyCatchComboCounter, LegacyRollingCounter and CatcherArea.
    // MIT licence retained in Core/Gameplay/LICENSE.osu.txt.
    private int comboCurrent, comboPrevious;
    private double comboChangedAt = double.NegativeInfinity;
    private float comboBreakAlpha;
    private uint comboColour;
    private float ComboOpacity(double time)
    {
        float age = (float)(time - comboChangedAt);
        return comboCurrent == 0 ? comboBreakAlpha * MathF.Pow(1 - Math.Clamp(age / 400, 0, 1), 2)
            : 1 - Math.Clamp((age - 1000) / 300, 0, 1);
    }
    private void DrawTestplayCombo(ICanvas c, float x, float y, float fieldScale)
        => DrawCombo(c, skin, x, y, fieldScale, comboCurrent, comboPrevious, comboColour,
            (float)(playhead - comboChangedAt), ComboOpacity(playhead), Chrome(0x151A22, Background));

    private static void DrawCombo(ICanvas c, CatchSkin? skin, float x, float y, float fieldScale,
        int comboCurrent, int comboPrevious, uint comboColour, float age, float alpha, uint background, bool animateText = true)
    {
        if (alpha <= 0) return;
        if (comboCurrent == 0)
        {
            float remaining = 1 - Math.Clamp(age / Math.Max(1, comboPrevious * 75f), 0, 1);
            Draw((int)Math.Round(comboPrevious * remaining * remaining), 1, 0xFFFFFF, alpha, false);
            return;
        }
        float burst = Math.Clamp(age / 400, 0, 1);
        Draw(comboCurrent, 1.5f + .4f * (1 - (1 - burst) * (1 - burst)), comboColour, alpha * (1 - burst), true);
        float scale = age < 250 ? .8f + .7f * MathF.Pow(1 - age / 250, 2)
            : age < 310 ? 1 + .1f * (age - 250) / 60 : age < 340 ? 1.1f - .1f * (age - 310) / 30 : 1;
        Draw(age < 250 ? comboPrevious : comboCurrent, scale, 0xFFFFFF, alpha, false);

        void Draw(int value, float scale, uint colour, float opacity, bool additive)
        {
            if (opacity <= 0) return;
            scale *= .8f * fieldScale;
            if (skin?.DrawCombo(c, value, x, y, scale, colour, opacity, additive) == true) return;
            if (!animateText)
            {
                if (additive) return;
                value = comboCurrent;
            }
            string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float size = 40 * scale;
            uint faded = 0;
            for (int shift = 0; shift <= 16; shift += 8)
                faded |= (uint)(((colour >> shift) & 255) * opacity + ((background >> shift) & 255) * (1 - opacity)) << shift;
            c.Text(text, x - c.MeasureText(text, size) / 2, y - size / 2, size, faded);
        }
    }

    private int bindingCapture = -1;
    private int[] draftTestplayKeys = [37, 39, 16];
    public bool CapturingTestplayKey => bindingCapture >= 0 && librarySettingsOpen;
    // Esc, Tab, F1–F3 and F12 belong to editor and testplay controls; OS/media keys cannot reliably reach both hosts.
    private static bool IsBindingKey(int key) => key is >= 65 and <= 90 or >= 48 and <= 57 or >= 33 and <= 40
        or >= 96 and <= 111 or >= 115 and <= 122 or >= 124 and <= 135 or >= 186 and <= 192 or >= 219 and <= 223
        or 8 or 12 or 13 or 16 or 17 or 18 or 20 or 32 or 45 or 46 or 144 or 145 or 226;
    private static string KeyName(int key) => key switch
    {
        37 => "←", 38 => "↑", 39 => "→", 40 => "↓", 16 => "Shift", 32 => "Space",
        8 => "Backspace", 12 => "Clear", 13 => "Enter", 17 => "Ctrl", 18 => "Alt", 20 => "Caps Lock",
        33 => "Page Up", 34 => "Page Down", 35 => "End", 36 => "Home", 45 => "Insert", 46 => "Delete",
        >= 96 and <= 105 => $"Num {key - 96}",
        106 => "Num *", 107 => "Num +", 108 => "Num Separator", 109 => "Num -", 110 => "Num .", 111 => "Num /",
        >= 112 and <= 135 => $"F{key - 111}", 144 => "Num Lock", 145 => "Scroll Lock",
        186 => ";", 187 => "=", 188 => ",", 189 => "-", 190 => ".", 191 => "/", 192 => "`",
        219 => "[", 220 => "\\", 221 => "]", 222 => "'", 223 => "OEM 8", 226 => "OEM 102",
        _ => ((char)key).ToString()
    };
    private static float TestplaySettingsContentHeight => OperatingSystem.IsWindows() ? 456 : 408;
    private float LatencyLabelWidth => Math.Clamp(SettingsContentWidth - 260, 100, 270);
    internal Rect TestplayLatencyBounds => new(SettingsContentX + LatencyLabelWidth, TestplaySettingsTop + 528,
        Math.Min(648, SettingsContentWidth) - LatencyLabelWidth, SettingsControlHeight);

    private static string LatencyLabel(TestplayLatencyMode mode) => L.Get(mode switch
    {
        TestplayLatencyMode.Optimal => "testplay.optimal",
        TestplayLatencyMode.PowerSaving => "testplay.powerSaving",
        TestplayLatencyMode.Unlimited => "testplay.unlimited",
        TestplayLatencyMode.VSync => "testplay.vsync",
        _ => "testplay.compatibility"
    });

    private void OpenLatencyMenu()
    {
        languageMenuOpen = false; menu = -1; contextItems.Clear();
        libraryField = bindingCapture = -1;
        foreach (var mode in Enum.GetValues<TestplayLatencyMode>())
            contextItems.Add(new((draftTestplayLatency == mode ? "✓ " : "") + LatencyLabel(mode),
                () => draftTestplayLatency = mode));
        float menuHeight = 12 + contextItems.Count * 32;
        var bounds = TestplayLatencyBounds;
        contextBounds = new(bounds.X, Math.Clamp(bounds.Bottom + 4, 0, Math.Max(0, height - menuHeight)), bounds.Width, menuHeight);
    }
    private float TestplaySettingsTop => SettingsTop - workspaceScroll;
    private float TestplaySettingsCellWidth => Math.Min(220, SettingsContentWidth / 3);
    internal Rect TestplayBindingBounds(int index) => new(SettingsContentX + index * TestplaySettingsCellWidth,
        TestplaySettingsTop + 188, TestplaySettingsCellWidth - 12, SettingsControlHeight);
    internal Rect TestplayStartupDelayBounds => new(SettingsContentX + 270, TestplaySettingsTop + 260,
        TestplaySettingsCellWidth * 3 - 12 - 270, SettingsControlHeight);
    internal Rect TestplaySpeedBounds => new(SettingsContentX + 270, TestplaySettingsTop + 300,
        TestplaySettingsCellWidth * 3 - 12 - 270, SettingsControlHeight);
    private void DrawTestplayBindings(ICanvas c)
    {
        workspaceScrollBounds = new(SettingsContentX, SettingsTop + 116, SettingsContentWidth + 12, SettingsBounds.Height - 208);
        workspaceScroll = Math.Clamp(workspaceScroll, 0, Math.Max(0, TestplaySettingsContentHeight - workspaceScrollBounds.Height));
        int firstHit = hits.Count;
        c.Clip(workspaceScrollBounds);
        float cell = TestplaySettingsCellWidth;
        c.Text(L.Get("testplay.keyBindingSettings"), SettingsContentX, TestplaySettingsTop + 124, SettingsSectionSize, Foreground, SettingsRight - SettingsContentX - 32, true);
        var leadIn = TestplayStartupDelayBounds;
        c.Text(L.Get("testplay.startupDelay"), SettingsContentX, leadIn.Y + (leadIn.Height - 17) / 2,
            SettingsTextSize, Foreground, 260, true);
        var valueBounds = new Rect(leadIn.X + 26, leadIn.Y, leadIn.Width - 52, leadIn.Height);
        c.Fill(valueBounds, Surface, 4); c.Stroke(valueBounds, Grid, radius: 4);
        string value = L.Get("testplay.startupDelayValue", draftTestplayStartupDelaySeconds);
        float valueWidth = c.MeasureText(value, SettingsTextSize);
        c.Text(value, valueBounds.X + (valueBounds.Width - valueWidth) / 2,
            valueBounds.Y + (valueBounds.Height - 17) / 2, SettingsTextSize, Foreground, valueWidth + 1);
        TimingButton(c, new(leadIn.X, leadIn.Y, 24, leadIn.Height), "‹",
            () => draftTestplayStartupDelaySeconds = Math.Max(0, draftTestplayStartupDelaySeconds - .5),
            enabled: draftTestplayStartupDelaySeconds > 0, flatArrow: true);
        TimingButton(c, new(leadIn.Right - 24, leadIn.Y, 24, leadIn.Height), "›",
            () => draftTestplayStartupDelaySeconds = Math.Min(5, draftTestplayStartupDelaySeconds + .5),
            enabled: draftTestplayStartupDelaySeconds < 5, flatArrow: true);
        var speed = TestplaySpeedBounds;
        c.Text(L.Get("testplay.speed"), SettingsContentX, speed.Y + (speed.Height - 17) / 2,
            SettingsTextSize, Foreground, 260, true);
        var speedValue = new Rect(speed.X + 26, speed.Y, speed.Width - 52, speed.Height);
        c.Fill(speedValue, Surface, 4); c.Stroke(speedValue, Grid, radius: 4);
        string speedText = L.Get("ui.zoomPercent", draftTestplaySpeed * 100);
        float speedWidth = c.MeasureText(speedText, SettingsTextSize);
        c.Text(speedText, speedValue.X + (speedValue.Width - speedWidth) / 2,
            speedValue.Y + (speedValue.Height - 17) / 2, SettingsTextSize, Foreground, speedWidth + 1);
        TimingButton(c, new(speed.X, speed.Y, 24, speed.Height), "‹",
            () => draftTestplaySpeed = Math.Max(.1, (Math.Round(draftTestplaySpeed * 100) - 5) / 100),
            enabled: draftTestplaySpeed > .1, flatArrow: true);
        TimingButton(c, new(speed.Right - 24, speed.Y, 24, speed.Height), "›",
            () => draftTestplaySpeed = Math.Min(1.5, (Math.Round(draftTestplaySpeed * 100) + 5) / 100),
            enabled: draftTestplaySpeed < 1.5, flatArrow: true);
        SettingsButton(c, new(SettingsContentX, TestplaySettingsTop + 336, Math.Min(280, SettingsContentWidth), SettingsControlHeight),
            L.Get(draftShowTestplayCombo ? "testplay.comboOn" : "testplay.comboOff"),
            () => draftShowTestplayCombo = !draftShowTestplayCombo, draftShowTestplayCombo);
        DrawBackgroundDimSetting(c, new(SettingsContentX, TestplaySettingsTop + 384, Math.Min(280, SettingsContentWidth), SettingsControlHeight), true);
        DrawTestplayCheckbox(c, new(SettingsContentX, TestplaySettingsTop + 480, SettingsContentWidth, SettingsControlHeight),
            L.Get("settings.forceBackgroundDim"), draftForceBackgroundDim, () => draftForceBackgroundDim = !draftForceBackgroundDim);
        DrawTestplayCheckbox(c, new(SettingsContentX, TestplaySettingsTop + 432, SettingsContentWidth, SettingsControlHeight),
            L.Get("settings.enableVideoStoryboard"), draftEnableVideoStoryboard, () => draftEnableVideoStoryboard = !draftEnableVideoStoryboard);
        if (OperatingSystem.IsWindows())
        {
            c.Text(L.Get("testplay.latency"), SettingsContentX, TestplayLatencyBounds.Y + 7,
                SettingsTextSize, Foreground, LatencyLabelWidth - 8, true);
            SettingsButton(c, TestplayLatencyBounds, LatencyLabel(draftTestplayLatency) + " ▾", OpenLatencyMenu);
        }
        string[] labels = ["testplay.left", "testplay.right", "testplay.dash"];
        for (int i = 0; i < 3; i++)
        {
            int action = i;
            c.Text(L.Get(labels[i]), SettingsContentX + i * cell, TestplaySettingsTop + 160, SettingsTextSize, Foreground, cell - 8, true);
            if (!FirstRunSetupVisible)
            {
                string id = i == 0 ? "moveLeft" : i == 1 ? "moveRight" : "dash";
                var command = ShortcutCommands.Single(cmd => cmd.Scope == ShortcutScope.Testplay && cmd.Id == id && cmd.Lazer == draftLazerEditing);
                string label = string.Join(" / ", CommandBindings(command, true).Select(BindingName));
                SettingsButton(c, TestplayBindingBounds(i), label.Length == 0 ? L.Get("shortcuts.unassigned") : label, () =>
                {
                    settingsCategory = SettingsCategory.Shortcuts; shortcutScope = ShortcutScope.Testplay;
                    shortcutLazer = draftLazerEditing; shortcutQuery = ""; workspaceScroll = 0;
                    BeginShortcutCapture(command, CommandBindings(command, true).Length > 0 ? 0 : -1);
                });
                continue;
            }
            SettingsButton(c, TestplayBindingBounds(i), bindingCapture == i ? L.Get("testplay.pressKey") : KeyName(draftTestplayKeys[i]),
                () => { libraryField = -1; bindingCapture = action; }, bindingCapture == i);
        }
        c.Unclip();
        ClipSettingsHits(firstHit);
        DrawSettingsScrollbar(c, TestplaySettingsContentHeight);
    }

    private void DrawTestplayCheckbox(ICanvas c, Rect bounds, string label, bool value, Action toggle)
    {
        var box = new Rect(bounds.X + 7, bounds.Y + (bounds.Height - 16) / 2, 16, 16);
        c.Fill(box, value ? Accent : Background, 2); c.Stroke(box, Muted, radius: 2);
        if (value)
        {
            c.Line(box.X + 3, box.Y + 8, box.X + 7, box.Y + 12, Background, 2);
            c.Line(box.X + 7, box.Y + 12, box.X + 13, box.Y + 4, Background, 2);
        }
        c.Text(label, bounds.X + 32, bounds.Y + (bounds.Height - 17) / 2,
            SettingsTextSize, Foreground, bounds.Width - 36);
        hits.Add(new(bounds, toggle, true));
    }

    private void CaptureTestplayKey(int key)
    {
        if (key == 27) { bindingCapture = -1; return; }
        if (!IsBindingKey(key)) return;
        int previous = Array.IndexOf(draftTestplayKeys, key);
        if (previous >= 0) draftTestplayKeys[previous] = draftTestplayKeys[bindingCapture];
        draftTestplayKeys[bindingCapture] = key;
        bindingCapture = -1;
    }
}
