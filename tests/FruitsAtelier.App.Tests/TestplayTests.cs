using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class TestplayTests
{
    public static void OpeningPreparation()
    {
        TestplayHeldKeyTests.Run();
        foreach (double first in new[] { 0d, 300, 2000, 5000 })
        foreach (bool audio in new[] { false, true })
        {
            var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
            var map = new MapDocument();
            map.Fruits.AddRange([new Fruit { TimeMs = first, X = 256 }, new Fruit { TimeMs = 10000, X = 256 }]);
            ui.LoadDocument(map);
            ui.View.UpdateTransport(0, 20000, audio, false, false, null, null);
            int starts = 0; var seeks = new List<double>();
            ui.View.RequestSeek = seeks.Add;
            ui.View.RequestTogglePlayback = () => starts++;
            ui.View.RequestPausePlayback = () => { };
            ui.View.StartTestplay();
            double start = Math.Min(0, first - 2000);
            double audioPosition = start;
            void Advance(double milliseconds)
            {
                clock.Advance(milliseconds);
                audioPosition += milliseconds * ui.View.PlaybackSpeed;
                if (audio) ui.View.UpdateTransport(audioPosition, 20000, true, true, false, null, null);
                ui.Paint();
            }
            Near(start, ui.View.PlayheadMs);
            if (start < 0)
            {
                Check(starts == (audio ? 1 : 0), "Audio starts with the negative preparation timeline");
                ui.Key(39); Advance(100); ui.View.KeyUp(39); ui.Paint();
                Check(ui.View.TestplayCatcherX > 256, "Preparation accepts movement");
                Near(start + 100, ui.View.PlayheadMs);
                ui.Key('P', ctrl: true); ui.View.KeyUp('P');
                clock.Advance(1000); ui.Paint(); Near(start + 100, ui.View.PlayheadMs);
                ui.Key('P', ctrl: true); ui.View.KeyUp('P');
                Check(!ui.View.TestplayPaused, "Quick pause resumes preparation immediately");
                ui.Paint(); Near(start + 100, ui.View.PlayheadMs);
                ui.View.SetPlaybackSpeed(1.5);
                Advance((-start - 100) / 1.5 + 1); Near(1.5, ui.View.PlayheadMs);
                if (audio)
                {
                    Check(starts == 2 && seeks.Count == 2 && seeks[0] == start && seeks[1] < 0,
                        "Only entry and resume request audio; zero does not seek or restart");
                    Advance(20); Near(31.5, ui.View.PlayheadMs);
                }
                ui.Key(82, ctrl: true); ui.View.KeyUp(82); Near(start, ui.View.PlayheadMs);
            }
            ui.View.StopTestplay();
            Check(ui.View.Document.ContentEquals(map), "Preparation preserves content");
        }
        var settings = new Ui(timeProvider: new ManualTime());
        var leadMap = new MapDocument(); leadMap.Fruits.Add(new Fruit { TimeMs = 300, X = 256 });
        var general = new OsuSection { Name = "General" }; general.Lines.Add("AudioLeadIn: 4000");
        leadMap.OriginalSections.Add(general); settings.LoadDocument(leadMap);
        settings.View.StartTestplay(); Near(-3700, settings.View.PlayheadMs); settings.View.StopTestplay();
        settings.View.LibrarySettings.TestplayStartupDelaySeconds = 5;
        settings.View.StartTestplay(); Near(-4700, settings.View.PlayheadMs); settings.View.StopTestplay();

        var driverClock = new ManualTime();
        var note = new ConvertedCatchObject(Guid.NewGuid(), 0, CatchObjectKind.Fruit, 0, 256, 256, 256, 0);
        var driver = new CatchTestplaySession(new CatchTestplay([note, note with { TimeMs = 10000 }], 5, -4000),
            new(-4000, 1, 0, true), -4000, true, false, 37, 39, 16, driverClock, 5, []);
        Check(driver.SkipIntro(-3000), "A negative skip target retains preparation");
        driver.UpdateAudio(9000, -1, 20000, true, true, false, false);
        Near(-3000, driver.Capture().TimeMs);
        driverClock.Advance(1); driver.UpdateAudio(-2999, 1, 20000, true, true, false, false);
        driverClock.Advance(2989); driver.UpdateAudio(-10, 2990, 20000, true, true, false, false);
        driverClock.Advance(10); driver.Tick();
        Near(0, driver.Capture().TimeMs);
        Check(driver.Combo == 1, "Worker ticks catch the zero-time note without waiting at zero");
        driverClock.Advance(10);
        driver.UpdateAudio(10, 3010, 20000, true, true, false, false);
        Near(10, driver.Capture().TimeMs);

        var skipUi = new Ui(timeProvider: new ManualTime());
        var skipMap = new MapDocument(); skipMap.Fruits.Add(new Fruit { TimeMs = 5000, X = 256 });
        var skipGeneral = new OsuSection { Name = "General" }; skipGeneral.Lines.Add("AudioLeadIn: 6000");
        skipMap.OriginalSections.Add(skipGeneral); skipUi.LoadDocument(skipMap);
        skipUi.View.UpdateTransport(0, 20000, true, false, false, null, null);
        int skipStarts = 0; double skipSeek = -1;
        skipUi.View.RequestSeek = value => skipSeek = value;
        skipUi.View.RequestTogglePlayback = () => skipStarts++;
        skipUi.View.StartTestplay(); skipUi.Key(32);
        Check(skipStarts == 1 && skipSeek == 2000, "Skipping preparation seeks the running audio timeline");
        skipUi.View.StopTestplay();
    }

    public static void RetryRendering()
    {
        foreach (bool paused in new[] { false, true })
        {
            var clock = new ManualTime();
            var ui = new Ui(timeProvider: clock);
            var map = new MapDocument(); map.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
            ui.LoadDocument(map);
            ui.View.UpdateTransport(0, 20000, true, false, false, null, null);
            bool observing = false;
            var boundaries = new List<string>();
            void PaintDuringRetry(string boundary)
            {
                if (!observing) return;
                ui.Paint();
                Check(ui.View.IsTestplaying && ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.hintQuickExit")),
                    $"Retry rendered the editor during {boundary}");
                boundaries.Add(boundary);
            }
            ui.View.RequestPausePlayback = () => PaintDuringRetry("audio pause");
            ui.View.RequestSeek = _ => PaintDuringRetry("audio seek");
            ui.View.RequestTogglePlayback = () => PaintDuringRetry("audio restart");
            ui.View.RequestPrepareHitsound = _ => PaintDuringRetry("sample preparation");
            ui.View.RequestRunTestplay = _ =>
            {
                PaintDuringRetry("driver creation");
                return new RetryDriver(() => PaintDuringRetry("driver disposal"));
            };
            ui.View.StartTestplay();
            if (paused) { ui.Key(27); ui.View.KeyUp(27); }
            observing = true;
            ui.Key(82, ctrl: true); ui.View.KeyUp(82);
            Check(ui.View.TestplayPaused, "Retry must prepare its replacement session paused");
            clock.Advance(600); ui.Paint();
            observing = false;
            Check(boundaries.Contains("driver disposal") && boundaries.Contains("sample preparation")
                && boundaries.Contains("audio seek") && boundaries.Contains("audio restart")
                && boundaries.Contains("driver creation"), "Retry must verify every reentrant setup boundary");
            Check(ui.View.IsTestplaying && !ui.View.TestplayPaused && ui.View.Document.ContentEquals(map),
                "Retry completes in gameplay without editing content");
            ui.View.StopTestplay();
        }
    }

    public static void RetryReactionTime()
    {
        foreach (int entry in new[] { 0, 1, 2, 3 })
        {
            var clock = new ManualTime();
            var ui = new Ui(false, clock);
            var map = new MapDocument { IsDemo = false, DurationMs = 20000 };
            map.Fruits.AddRange([new() { TimeMs = 5100, X = 256 }, new() { TimeMs = 15000, X = 256 }]);
            ui.LoadDocument(map);
            ui.View.LibrarySettings.TestplayStartupDelaySeconds = 0;
            ui.View.UpdateTransport(5000, 20000, true, false, false, null, null);
            ui.View.UpdateTransport(5000, 20000, false, false, false, null, null);
            CatchTestplaySession? driven = null;
            ui.View.RequestRunTestplay = session => { driven = session; return new RetryDriver(() => { }); };
            ui.View.StartTestplay(); ui.Key(9); ui.View.KeyUp(9);
            if (entry >= 2) { ui.Key(27); ui.View.KeyUp(27); }
            if (entry == 0) { ui.Key(82, ctrl: true); ui.View.KeyUp(82); }
            if (entry == 1) { ui.Key(192); clock.Advance(300); ui.Paint(); ui.View.KeyUp(192); }
            if (entry == 2) { ui.Key(40); ui.View.KeyUp(40); ui.Key(13); ui.View.KeyUp(13); }
            if (entry == 3)
            {
                clock.Advance(300); ui.Paint();
                ui.ClickText(L.Get("testplay.retry"));
            }
            Check(driven!.Paused && ui.View.TestplayPaused && !ui.View.TestplayPauseMenuVisible,
                "Every retry entry must create a paused session with a reaction transition");
            clock.Advance(599); driven.Tick(); ui.Paint();
            Near(5000, ui.View.PlayheadMs);
            Check(ui.View.TestplayCombo == 0 && ui.View.TestplayAutoplay, "Countdown must not judge nearby notes or reset autoplay");
            clock.Advance(1); ui.Paint();
            Check(!driven.Paused && !ui.View.TestplayPaused, "Every retry resumes at the 600 ms deadline");
            clock.Advance(100); driven.Tick(); ui.Paint();
            Check(ui.View.TestplayCombo == 1, "A nearby note must remain catchable after the reaction transition");
            ui.View.StopTestplay();
        }
    }

    private sealed class RetryDriver(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }

    public static void RetryAndSteppedSpeed()
    {
        var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
        var map = new MapDocument(); map.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
        ui.LoadDocument(map);
        ui.View.LibrarySettings.TestplayStartupDelaySeconds = 1;
        ui.View.UpdateTransport(3000, 20000, true, false, false, null, null);
        ui.View.UpdateTransport(3000, 20000, false, false, false, null, null);
        var before = ui.View.Document.DeepClone();
        ui.View.StartTestplay(); Near(2000, ui.View.PlayheadMs);
        ui.Key(38, ctrl: true); Near(1, ui.View.PlaybackSpeed);
        Check(!ui.View.VolumePopoverVisible, "Manual speed shortcut must not adjust volume");
        ui.View.KeyUp(38);
        ui.Key(9); ui.View.KeyUp(9);
        clock.Advance(100); ui.Paint();
        double position = ui.View.PlayheadMs;
        ui.Key(38, ctrl: true); Near(1.25, ui.View.PlaybackSpeed); Near(position, ui.View.PlayheadMs);
        ui.View.KeyUp(38);
        ui.Key(40, ctrl: true, shift: true); Near(1.2, ui.View.PlaybackSpeed); ui.View.KeyUp(40);
        ui.Key(27); ui.View.KeyUp(27);
        ui.Key(38, ctrl: true, shift: true); Near(1.25, ui.View.PlaybackSpeed); ui.View.KeyUp(38);
        ui.Key(13); ui.View.KeyUp(13);
        clock.Advance(600); ui.Paint();
        Check(!ui.View.TestplayPaused, "Paused speed adjustment must retain Continue selection");
        ui.View.SetPlaybackSpeed(1.5); ui.Key(38, ctrl: true); Near(1.5, ui.View.PlaybackSpeed); ui.View.KeyUp(38);
        ui.View.SetPlaybackSpeed(.1); ui.Key(40, ctrl: true, shift: true); Near(.1, ui.View.PlaybackSpeed); ui.View.KeyUp(40);
        ui.View.SetPlaybackSpeed(1.25);
        ui.Key(82, ctrl: true);
        Near(2000, ui.View.PlayheadMs);
        Check(ui.View.TestplayAutoplay && ui.View.TestplayPaused, "Retry retains autoplay during its reaction countdown");
        clock.Advance(100); ui.Key(82, ctrl: true); Near(2000, ui.View.PlayheadMs);
        clock.Advance(500); ui.Paint();
        clock.Advance(100); ui.Key(82, ctrl: true); Near(2125, ui.View.PlayheadMs);
        ui.View.KeyUp(82); ui.Key(82, ctrl: true); Near(2000, ui.View.PlayheadMs); ui.View.KeyUp(82);
        clock.Advance(600); ui.Paint();
        ui.Key(27); ui.View.KeyUp(27); ui.Key(82, ctrl: true); ui.View.KeyUp(82);
        Check(ui.View.TestplayPaused && !ui.View.TestplayPauseMenuVisible, "Paused retry begins the reaction countdown");
        ui.Key(82, ctrl: true); ui.View.CancelInteraction(preserveTestplay: true);
        clock.Advance(100); ui.Key(82, ctrl: true); Near(2000, ui.View.PlayheadMs); ui.View.KeyUp(82);
        ui.Key(112); Near(3000, ui.View.PlayheadMs);
        Check(ui.View.Document.ContentEquals(before), "Retry and speed preserve content");

        var audioClock = new ManualTime();
        var audio = new Ui(timeProvider: audioClock); audio.LoadDocument(map);
        audio.View.LibrarySettings.TestplayStartupDelaySeconds = 1;
        audio.View.UpdateTransport(3000, 20000, true, false, false, null, null);
        var requests = new List<string>();
        audio.View.RequestPausePlayback = () => requests.Add("pause");
        audio.View.RequestSeek = time => requests.Add($"seek:{time}");
        audio.View.RequestTogglePlayback = () => requests.Add("play");
        audio.View.StartTestplay(); requests.Clear();
        audio.Key(82, ctrl: true); audio.View.KeyUp(82);
        Check(requests.SequenceEqual(["pause", "seek:2000"]), "Running retry pauses and seeks audio without starting it during the countdown");
        audioClock.Advance(599); audio.Paint();
        Check(requests.SequenceEqual(["pause", "seek:2000"]) && audio.View.TestplayPaused, "Retry started audio before the reaction deadline");
        audioClock.Advance(1); audio.Paint();
        Check(requests.SequenceEqual(["pause", "seek:2000", "seek:2000", "play"]) && !audio.View.TestplayPaused,
            "Retry resumes audio and judgement together after 600 ms");
        audio.View.StopTestplay();
    }

    public static void AutoplaySpeed()
    {
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (double initial in new[] { .75, 1, 1.5 })
            {
                L.SetLanguage(locale);
                var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
                var map = new MapDocument(); map.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
                ui.LoadDocument(map); var before = ui.View.Document.DeepClone();
                ui.View.SetPlaybackSpeed(initial);
                ui.View.LibrarySettings.TestplaySpeed = initial;
                var requested = new List<double>(); ui.View.RequestPlaybackSpeed = requested.Add;
                ui.View.StartTestplay();
                ui.Key(114); ui.View.KeyUp(114); Near(initial, ui.View.PlaybackSpeed);
                ui.Paint();
                Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.maximumCombo", 1))
                    && ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.maximumDroplets", 0)), "Full-map totals appear before autoplay starts");
                Check(requested.Count == 0, "Manual F3 does not change audio speed");
                ui.Key(9); ui.View.KeyUp(9);
                clock.Advance(100); ui.Paint(); Near(100 * initial, ui.View.PlayheadMs);
                ui.Key(114); ui.Key(114);
                double next = initial == 1 ? 1.5 : 1;
                Near(next, ui.View.PlaybackSpeed); Near(100 * initial, ui.View.PlayheadMs);
                Check(requested.SequenceEqual([next]), "F3 sends one audio speed change per press");
                clock.Advance(100); ui.Paint(); Near(100 * (initial + next), ui.View.PlayheadMs);
                var hint = ui.Canvas.Texts.Single(t => t.Value == L.Get("testplay.hintSpeed"));
                Check(hint.Value == "F3: change autoplay speed" && hint.X == 12, "Testplay uses the osu shortcut text");
                ui.View.KeyUp(114);
                ui.Key('P', ctrl: true); ui.View.KeyUp('P');
                double paused = ui.View.PlayheadMs;
                clock.Advance(1000); ui.Key(114); ui.View.KeyUp(114);
                double resumed = next == 1 ? 1.5 : 1;
                Near(resumed, ui.View.PlaybackSpeed); Near(paused, ui.View.PlayheadMs);
                ui.Key('P', ctrl: true); ui.View.KeyUp('P');
                Check(!ui.View.TestplayPaused, "Quick pause resumes autoplay immediately");
                clock.Advance(100); ui.Paint(); Near(paused + 100 * resumed, ui.View.PlayheadMs);
                ui.Key(114); ui.View.CancelInteraction(preserveTestplay: true);
                ui.Key(114); Near(resumed, ui.View.PlaybackSpeed);
                ui.View.StopTestplay(); ui.View.StartTestplay(); ui.Key(9); ui.View.KeyUp(9);
                ui.Key(114); Near(resumed == 1 ? 1.5 : 1, ui.View.PlaybackSpeed);
                Check(ui.View.Document.ContentEquals(before), "Speed changes preserve beatmap content");
                ui.View.StopTestplay();
            }
        }
        finally { L.SetLanguage(language); }
    }

    public static void BookmarksDuringTestplay()
    {
        var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
        var map = new MapDocument { DurationMs = 12000 };
        map.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
        ui.LoadDocument(map);
        ui.View.StartTestplay();
        clock.Advance(500); ui.Paint();
        ui.Key('B', ctrl: true);
        Check(ui.View.IsTestplaying && OsuTimeline.Bookmarks(ui.View.Document).SequenceEqual([500]),
            "Ctrl+B must add a bookmark at the live testplay position");
        ui.Key('B', ctrl: true);
        Check(OsuTimeline.Bookmarks(ui.View.Document).Count == 1, "Held Ctrl+B repeated the bookmark edit");
        ui.View.KeyUp('B');
        ui.Key('B', ctrl: true, shift: true);
        Check(ui.View.IsTestplaying && OsuTimeline.Bookmarks(ui.View.Document).Count == 0,
            "Ctrl+Shift+B must remove the nearby bookmark during testplay");
        ui.View.KeyUp('B');
        ui.View.StopTestplay();
        ui.Key(90, ctrl: true);
        Check(OsuTimeline.Bookmarks(ui.View.Document).SequenceEqual([500]), "Testplay bookmark removal did not undo");
    }

    public static void PauseAndExitShortcuts()
    {
        var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
        var map = new MapDocument(); map.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
        ui.LoadDocument(map); ui.Key(36); var before = ui.View.Document.DeepClone();
        ui.View.StartTestplay(); clock.Advance(500); ui.Paint();
        ui.Key('P', ctrl: true); ui.Key('P', ctrl: true);
        Check(ui.View.TestplayPaused, "held pause toggles only once");
        clock.Advance(2000); ui.Key(39); ui.Paint();
        Near(500, ui.View.PlayheadMs); Near(256, ui.View.TestplayCatcherX);
        Check(!ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.paused")), "Quick pause preserves the gameplay view");
        Check(!ui.View.TestplayPauseMenuVisible, "Quick pause has no interactive menu");
        ui.View.KeyUp('P'); ui.Key('P', ctrl: true); ui.View.KeyUp('P');
        Check(!ui.View.TestplayPaused, "Ctrl+P resumes immediately");
        clock.Advance(100); ui.Paint(); Near(600, ui.View.PlayheadMs);
        ui.Key('P', ctrl: true); ui.View.KeyUp('P');
        clock.Advance(1000); ui.Paint(); Near(600, ui.View.PlayheadMs);
        ui.Key(27); ui.Key(27);
        Check(!ui.View.TestplayPaused && !ui.View.TestplayPauseMenuVisible, "Esc resumes quick pause once without opening a menu");
        ui.View.KeyUp(27); ui.View.KeyUp(39);
        ui.Key(27); ui.View.KeyUp(27);
        Check(ui.View.TestplayPauseMenuVisible, "Esc opens the pause menu during gameplay");
        ui.Key('P', ctrl: true); ui.View.KeyUp('P');
        Check(!ui.View.TestplayPaused, "Ctrl+P resumes from the pause menu immediately");
        ui.Key(113); Check(!ui.View.IsTestplaying, "F2 exits"); Near(600, ui.View.PlayheadMs);
        ui.View.StartTestplay(); clock.Advance(250); ui.Paint(); ui.Key(112);
        Near(600, ui.View.PlayheadMs); Check(!ui.View.IsTestplaying && ui.View.Document.ContentEquals(before), "F1 returns to testplay start without edits");

        double now = clock.GetTimestamp() * 1000d / clock.TimestampFrequency;
        var objects = CatchStreamConverter.Convert(map).Objects;
        var session = new CatchTestplaySession(new CatchTestplay(objects, 5, 0), new CatchTestplayClock(0, 1, now, false),
            0, true, true, 37, 39, 16, clock, 5, []);
        session.TogglePause(); clock.Advance(1000);
        session.UpdateAudio(40, now, 20000, true, false, false, false);
        Check(!session.Ended && session.Paused, "audio pause does not end testplay");
        session.TogglePause(); session.UpdateAudio(40, now, 20000, true, false, false, false);
        Check(!session.Ended, "resume waits for asynchronous audio start");
        now = clock.GetTimestamp() * 1000d / clock.TimestampFrequency;
        session.UpdateAudio(50, now, 20000, true, true, false, false);
        clock.Advance(20); session.Tick();
        Check(!session.Ended && session.Capture().TimeMs >= 50 && session.Capture().TimeMs < 100, "audio resume does not include paused wall time");
    }

    public static void AutoplaySwitching()
    {
        var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
        var map = new MapDocument();
        map.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 0 }, new Fruit { TimeMs = 1100, X = 512 },
            new Fruit { TimeMs = 2000, X = 200 }, new Fruit { TimeMs = 10000, X = 256 }]);
        ui.LoadDocument(map); var snapshot = map.DeepClone(); int sounds = 0;
        ui.View.RequestHitsound = _ => sounds++;
        ui.View.StartTestplay();
        clock.Advance(1500); ui.Paint();
        ui.Key(9); ui.Key(9);
        Check(ui.View.TestplayAutoplay && ui.View.PlayheadMs == 500, "Tab enables autoplay once without seeking");
        clock.Advance(100); ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.autoplayEntered")), "entering autoplay shows the centered notice");
        clock.Advance(500); ui.Paint();
        Check(ui.View.TestplayCombo == 2 && sounds > 0, "autoplay catches distant notes and dispatches live sounds");
        Near(512, ui.View.TestplayCatcherX);
        ui.Key(39); clock.Advance(100); ui.Paint();
        Check(!ui.View.TestplayAutoplay && ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.autoplayExited")),
            "movement exits autoplay and shows the exit notice");
        ui.View.KeyUp(39);
        ui.View.CancelInteraction(preserveTestplay: true);
        Check(ui.View.IsTestplaying, "focus loss keeps testplay running");
        ui.View.KeyUp(9);
        double before = ui.View.TestplayCatcherX;
        clock.Advance(10); ui.Paint(); Near(before, ui.View.TestplayCatcherX);
        ui.Key(37); clock.Advance(20); ui.View.KeyUp(37);
        Near(before - 10, ui.View.TestplayCatcherX);
        Check(ui.View.Document.ContentEquals(snapshot), "autoplay never edits the map");
        ui.View.StopTestplay(); ui.View.StartTestplay();
        Check(!ui.View.TestplayAutoplay, "each testplay begins in manual mode");
    }

    public static void VisualTransformsAndColours()
    {
        ConvertedCatchObject Note(CatchObjectKind kind) => new(Guid.NewGuid(), 0, kind, 1234, 256, 256, 256, 0);
        var fruit = Note(CatchObjectKind.Fruit); var banana = Note(CatchObjectKind.Banana); var drop = Note(CatchObjectKind.Droplet);
        Near(.711679995059967, CatchObjectVisual.RandomSingle(1234, 1));
        Near(8.4672, CatchObjectVisual.At(fruit, 0, 5).Rotation);
        Check(CatchObjectVisual.At(fruit, 0, 5) == CatchObjectVisual.At(fruit, 1234, 5), "fruit rotation remains deterministic through fall and seek");
        var start = CatchObjectVisual.At(banana, 34, 5); var end = CatchObjectVisual.At(banana, 1234, 5);
        Check(start.Scale > end.Scale && start.Rotation != end.Rotation, "banana rotates and shrinks during approach");
        Near(1, end.Scale);
        Check(end == CatchObjectVisual.At(banana, 1600, 5, true), "caught bananas retain arrival rotation and size");
        Check(CatchObjectVisual.At(banana, 1400, 5).Scale < end.Scale, "missed bananas continue their transforms");
        Check(CatchObjectVisual.At(drop, 1234, 5).Rotation > CatchObjectVisual.At(drop, 34, 5).Rotation, "droplets spin during approach");
        var clock = new ManualTime(); var ui = new Ui(timeProvider: clock);
        var map = new MapDocument();
        map.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 256 }, new Fruit { TimeMs = 2000, X = 256 },
            new Fruit { TimeMs = 3000, X = 256, OriginalLine = "256,192,3000,37,0" }, new Fruit { TimeMs = 10000, X = 256 }]);
        var colours = new OsuSection { Name = "Colours" };
        colours.Lines.Add("Combo1 : 255,0,0"); colours.Lines.Add("Combo2 : 0,255,0"); colours.Lines.Add("Combo3 : 0,0,255");
        map.OriginalSections.Add(colours);
        ui.LoadDocument(map); ui.View.StartTestplay();
        clock.Advance(2000); ui.Paint();
        Check(ui.Canvas.Circles.Any(c => c.Color == 0x99FF99 && c.Filled), "first combo keeps the beatmap hue in the brighter fallback palette");
        clock.Advance(1000); ui.Paint();
        Check(ui.Canvas.Circles.Any(c => c.Color == 0x99FF99 && c.Filled)
            && ui.Canvas.Circles.Any(c => c.Color == 0x9999FF && c.Filled), "successive fruits in one combo retain distinct colours on the plate");
        clock.Advance(1000); ui.Paint();
        Check(ui.Canvas.Circles.Any(c => c.Color == 0xFF9999 && c.Filled), "Catch cycles the palette independently of the NC skip");
        ui.View.StopTestplay();
        string folder = Path.GetFullPath("artifacts/tests/visual-rotation-skin"); Directory.CreateDirectory(folder);
        byte[] header = new byte[24]; new byte[] {137, 80, 78, 71, 13, 10, 26, 10}.CopyTo(header, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(8), 13);
        "IHDR"u8.CopyTo(header.AsSpan(12));
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(16), 128);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(20), 128);
        foreach (string name in new[] { "pear", "grapes", "apple", "orange" }) File.WriteAllBytes(Path.Combine(folder, "fruit-" + name + ".png"), header);
        ui.View.LoadSkin(folder); ui.Paint();
        Check(ui.Canvas.Sprites.Count > 0 && ui.Canvas.Sprites.All(s => s.Rotation == 0), "main editing canvas keeps fruit static");
        ui.View.UpdateTransport(900, 20000, true, false, false, null, null);
        ui.OpenPreview(); ui.Paint();
        Check(ui.Canvas.Sprites.Any(s => s.Rotation != 0), "right-hand preview applies fruit rotation");
        ui.View.StartTestplay(); clock.Advance(100); ui.Paint();
        Check(ui.Canvas.Sprites.Any(s => s.Rotation != 0), "F5 playtest applies the same fruit rotation");
        ui.View.StopTestplay();
        var catchMap = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[Difficulty]\nSliderMultiplier:1\nSliderTickRate:1\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,192,1000,1,0\n200,192,1100,1,0\n160,192,1200,22,0,L|300:192,1,140\n300,192,2000,1,0\n");
        var parents = new[] { catchMap.Fruits[0].Id, catchMap.Fruits[1].Id,
            catchMap.ImportedSliders[0].Id, catchMap.Fruits[2].Id };
        var colourMethod = typeof(FruitsAtelier.App.Editor.EditorView).GetMethod("ObjectColour",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        CheckColours([0x00CA00, 0x127CFF, 0xF21839, 0xFFC000]);
        catchMap.OriginalSections.Add(colours);
        CheckColours([0x00FF00, 0x0000FF, 0xFF0000, 0x00FF00]);
        void CheckColours(uint[] expected)
        {
            ui.LoadDocument(catchMap);
            for (int i = 0; i < parents.Length; i++)
            {
                var children = ui.View.Conversion.Objects.Where(o => o.SourceId == parents[i]).ToArray();
                Check(children.Length > 0, "colour fixture has converted children");
                foreach (var child in children)
                    Check((uint)colourMethod.Invoke(ui.View, [child])! == expected[i],
                        "Catch colours advance once per circle or slider, independently of NC skips");
            }
        }
        Check(ui.View.Conversion.Objects.Any(o => o.Kind == CatchObjectKind.Droplet)
            && ui.View.Conversion.Objects.Any(o => o.Kind == CatchObjectKind.TinyDroplet),
            "colour fixture covers droplets and tiny droplets");
    }
    public static void EscapeReturnsToEditor()
    {
        var ui = new Ui(timeProvider: new ManualTime());
        var map = new MapDocument();
        map.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
        ui.LoadDocument(map);
        ui.Resize(1440, 900);
        ui.View.StartTestplay();
        ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.hintQuickExit")), "testplay shows legacy shortcuts");
        var stage = ui.Canvas.Clips.Last();
        Check(stage.Y == 0 && stage.Height == 900, "landscape testplay uses full available height");
        ui.View.PointerDown(1340, 24, 0, false, false); ui.View.PointerUp(1340, 24, 0);
        Check(ui.View.IsTestplaying, "the upper-right canvas has no exit hit target");
        ui.Resize(600, 900);
        stage = ui.Canvas.Clips.Last();
        Check(stage.X == 0 && stage.Width == 600 && stage.Y == 225 && stage.Height == 450,
            "tall windows use full width and center the playfield without stretching");
        ui.Key(27); ui.Paint();
        Check(ui.View.TestplayPauseMenuVisible && !ui.View.LibraryVisible && ui.View.HasEditorProject,
            "Escape opens the pause menu");
        ui.Key(27); ui.Paint(); ui.Key(27);
        Check(!ui.View.LibraryVisible && ui.View.HasEditorProject,
            "held Escape cannot continue through the editor into Library");
        ui.Key(38); ui.Key(13);
        Check(!ui.View.IsTestplaying, "Up selects Back and Enter returns to the editor");
        ui.View.KeyUp(27); ui.Key(27);
        Check(ui.View.LibraryVisible, "a fresh Escape press retains editor navigation");
        ui.View.KeyUp(27); ui.LoadDocument(map); ui.View.StartTestplay(); ui.Key(27);
        ui.View.CancelInteraction(); ui.Key(27);
        Check(ui.View.LibraryVisible, "focus loss clears Escape suppression when key-up is lost");
    }
    public static void LivePlate()
    {
        ConvertedCatchObject Note(double time, double x, CatchObjectKind kind = CatchObjectKind.Fruit)
            => new(Guid.NewGuid(), 0, kind, time, x, x, x, 0);
        var notes = new[] { Note(100, 256), Note(200, 258), Note(300, 256, CatchObjectKind.Droplet),
            Note(400, 256, CatchObjectKind.TinyDroplet), Note(500, 256) };
        var ends = new HashSet<(Guid, int)> { (notes[^1].SourceId, 0) };
        var auto = new CatchAutoPreview(notes, 5);
        var preview = new CatchPlatePreview(notes, auto, 5, ends);
        var live = new CatchPlate(5);
        foreach (var note in notes) live.Judge(note, auto.At(note.TimeMs).X, true, ends.Contains((note.SourceId, 0)));
        foreach (double time in new[] { 100d, 250, 400, 500, 625, 1000, 1250, 200 })
            Check(preview.At(time, 300).SequenceEqual(live.At(time, 300)), "live and preview share stack, explosion and rewind trajectories");
        var clock = new ManualTime();
        var game = new CatchTestplay([notes[0], Note(200, 0), notes[^1]], 5, 0);
        int sounds = 0;
        var session = new CatchTestplaySession(game, new(0, 1, 0, false), 0, false, false,
            37, 39, 16, clock, 5, ends, _ => sounds++);
        clock.Advance(100); session.Tick();
        var frozen = session.Capture();
        clock.Advance(100); session.Tick();
        var missed = session.Capture();
        Check(missed.Plate.Length == 1 && missed.MissedObjects.Length == 1 && sounds == 1, "only catches enter the stack and emit sound without rendering");
        Check(missed.Hit300 == 1 && missed.Misses == 1 && frozen.Hit300 == 1 && frozen.Misses == 0,
            "Judgement counts survive effect snapshots without mutating previous frames");
        session.SetKey(39, true); clock.Advance(20); session.SetKey(39, false);
        Check(session.Capture().Plate[0].X > frozen.Plate[0].X && frozen.X == 256, "stack follows movement while detached snapshots stay unchanged");
        clock.Advance(280); session.Tick();
        Check(session.Capture().Plate.Length == 2 && !session.Ended, "combo end releases the caught stack");
        clock.Advance(750); session.Tick();
        Check(session.Ended && session.Capture().Plate.Length == 0, "final explosion finishes before automatic return");
        var drop = new CatchPlate(5);
        drop.Judge(notes[0], 256, true, false); drop.Judge(notes[^1], 256, false, true);
        var before = drop.At(500, 256).Single(); var after = drop.At(600, 400).Single();
        Check(after.Y > before.Y && after.X == before.X && after.Opacity < before.Opacity, "missed combo end drops the previous stack at its release position");
        var uiClock = new ManualTime();
        var ui = new Ui(timeProvider: uiClock);
        ui.View.LibrarySettings.CatchHitLighting = CatchHitLightingMode.On;
        ui.View.LibrarySettings.UseFixedHitLightingColour = true;
        ui.View.LibrarySettings.HitLightingColour = 0x16C2EF;
        var map = new MapDocument();
        map.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 256 }, new Fruit { TimeMs = 5000, X = 256 }]);
        ui.LoadDocument(map); ui.OpenPreview(); ui.View.UpdateTransport(1100, 10000, true, false, false, null, null); ui.Paint();
        AssertCatcherInFront();
        ui.View.UpdateTransport(1100, 10000, false, false, false, null, null);
        ui.View.LibrarySettings.TestplayStartupDelaySeconds = 1;
        ui.View.StartTestplay(); uiClock.Advance(1000); ui.Paint();
        AssertCatcherInFront();
        int combo = ui.View.TestplayCombo;
        ui.View.LibrarySettings.ShowTestplayFruitStack = false; ui.Paint();
        var hiddenCommands = ui.Canvas.Operations.Where(op => op.Clip is not null).ToArray();
        var catcher = hiddenCommands.First(op => op.Dot is { Color: 0xB5C9D0 });
        Check(!hiddenCommands.Any(op => op.Dot is { Filled: true, Color: 0xFFFFFF } && op.Order < catcher.Order)
            && ui.View.TestplayCombo == combo, "Hidden fruit stack must preserve judgments and hide caught sprites.");
        ui.View.LibrarySettings.ShowTestplayFruitStack = true; ui.Paint(); AssertCatcherInFront();
        ui.View.LibrarySettings.ShowTestplayFruitStack = false; ui.View.StopTestplay();
        ui.View.UpdateTransport(1100, 10000, true, false, false, null, null); ui.Paint(); AssertCatcherInFront();
        void AssertCatcherInFront()
        {
            Check(ui.Canvas.Sprites.Count(s => s.Additive && s.Tint == 0x16C2EF) == 2,
                "Preview and live testplay share the beam colour without tinting caught fruit.");
            var commands = ui.Canvas.Operations.Where(op => op.Clip is { } clip &&
                (ui.View.IsTestplaying || clip == ui.View.PreviewViewport)).ToArray();
            var body = commands.First(op => op.Dot is { Color: 0xB5C9D0 });
            Check(commands.Any(op => op.Dot is { Filled: true, Color: 0xFFFFFF } && op.Order < body.Order),
                "Caught fruit is drawn before the catcher body in preview and testplay");
        }
    }
    public static void MovementAndJudgement()
    {
        ConvertedCatchObject Note(double time, double x, CatchObjectKind kind = CatchObjectKind.Fruit)
            => new(Guid.NewGuid(), 0, kind, time, x, x, x, 0);
        var game = new CatchTestplay([Note(100, 256), Note(200, 306), Note(300, 406),
            Note(350, 0, CatchObjectKind.TinyDroplet), Note(400, 0, CatchObjectKind.Banana), Note(500, 0)], 5, 0);
        game.Advance(100, false, false, false); Check(game.Combo == 1, "fruit catch increments combo");
        game.Advance(200, false, true, false); Near(306, game.X); Check(game.Combo == 2, "walk catches fruit");
        game.Advance(300, false, true, true); Near(406, game.X); Check(game.Combo == 3, "dash catches fruit");
        game.Advance(400, true, true, false); Near(406, game.X); Check(game.Combo == 3, "tiny/banana misses preserve combo; opposing keys cancel");
        game.Advance(500, false, false, false); Check(game.Combo == 0 && game.Finished, "miss breaks combo and last judgement completes");
        Check(game.Hit300 == 3 && game.Hit100 == 0 && game.Hit50 == 0 && game.Misses == 1, "Live counts exclude missed tiny droplets and bananas from Miss");
        game.Advance(2000, true, false, true); Near(0, game.X); Check(game.FacingLeft, "left movement flips catcher");
        game.Advance(3000, false, true, true); Near(512, game.X); Check(!game.FacingLeft, "right movement restores catcher");

        var skipped = new CatchTestplay([Note(0, 0), Note(100, 256), Note(200, 256, CatchObjectKind.Droplet)], 5, 100);
        skipped.Advance(100, false, false, false); Check(skipped.Combo == 1, "past notes skipped; exact start included");
        skipped.Advance(200, false, false, false); Check(skipped.Combo == 2, "droplets count towards combo");
        var edge = new CatchTestplay([Note(100, 256d + CatchSize.CatchWidth(5) / 2)], 5, 0);
        edge.Advance(100, false, false, false); Check(edge.Combo == 1, "catch boundary is inclusive like osu");
        var hyper = new CatchTestplay([Note(100, 256), Note(200, 456)], 5, 0);
        hyper.Advance(100, false, false, false); Check(hyper.HyperDashing, "caught hyper fruit boosts movement");
        hyper.Advance(180, false, true, true); Check(hyper.X > 430, "hyper speed exceeds ordinary dash");
        hyper.Advance(200, false, true, false); Check(hyper.Combo == 2, "hyper target is catchable");
        var autoplay = new CatchAutoPreview([Note(1000, 100), Note(2000, 400), Note(3000, 400)], 5);
        Check(autoplay.FacingLeftAt(1000) && !autoplay.FacingLeftAt(2000) && !autoplay.FacingLeftAt(3000), "autoplay facing follows movement and persists while idle");
        var stream = new[] { Note(100, 306), Note(200, 356), Note(300, 406) };
        var coarse = new CatchTestplay(stream, 5, 0); var fine = new CatchTestplay(stream, 5, 0);
        coarse.Advance(300, false, true, false);
        for (int i = 1; i <= 300; i++) fine.Advance(i, false, true, false);
        Check(coarse.Combo == 3 && coarse.Combo == fine.Combo, "judgements split at note times across a delayed frame"); Near(coarse.X, fine.X);
    }

    public static void EditorLifecycle()
    {
        var map = new MapDocument { CircleSize = 5 };
        map.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 256 }, new Fruit { TimeMs = 2000, X = 356 }, new Fruit { TimeMs = 5000, X = 256 }]);
        var clock = new ManualTime();
        var ui = new Ui(timeProvider: clock); ui.LoadDocument(map);
        void Transport(double position, double duration, bool ready, bool playing, bool loading, string? error, string? filename)
        {
            clock.AudioPosition(position);
            ui.View.UpdateTransport(position, duration, ready, playing, loading, error, filename);
        }
        var snapshot = ui.View.Document.DeepClone();
        int starts = 0, pauses = 0, sounds = 0, scheduled = 0;
        ui.View.RequestTogglePlayback = () => starts++;
        ui.View.RequestPausePlayback = () => pauses++;
        ui.View.RequestHitsound = _ => sounds++;
        ui.View.RequestScheduleHitsound = (_, _) => scheduled++;
        Transport(1000, 6000, true, false, false, null, null);
        ui.Key(116); Check(ui.View.IsTestplaying && starts == 1, "F5 enters from playhead");
        Transport(1000, 6000, true, true, false, null, null);
        Check(ui.View.TestplayCombo == 0 && sounds == 0, "pending play intent must not judge the first note before the device advances");
        Transport(1000.001, 6000, true, true, false, null, null);
        Check(ui.View.TestplayCombo == 1 && (OperatingSystem.IsWindows()
            ? sounds == 0 && scheduled > 0
            : sounds > 0 && scheduled == 0), "live catches use the platform hitsound callback");
        ui.Key(39); ui.Key(39);
        Transport(1100, 6000, true, true, false, null, null); Near(306, ui.View.TestplayCatcherX);
        ui.View.KeyUp(39);
        Transport(1200, 6000, true, true, false, null, null); Near(306, ui.View.TestplayCatcherX);
        ui.Key(16); ui.Key(39);
        Transport(1250, 6000, true, true, false, null, null); Near(356, ui.View.TestplayCatcherX);
        ui.View.KeyUp(39); ui.View.KeyUp(16);
        Transport(2000, 6000, true, true, false, null, null); ui.Paint();
        Check(ui.View.TestplayCombo == 2 && ui.Canvas.Texts.Any(t => t.Value == "2"), "combo burst renders after live catches");
        var before = ui.Canvas.Texts.Single(t => t.Value == "2").X;
        ui.Key(39); Transport(2100, 6000, true, true, false, null, null); ui.Paint();
        Check(ui.Canvas.Texts.Single(t => t.Value == "2").X > before, "combo follows catcher");
        ui.View.PointerDoubleClick(ui.Plot.X + 10, ui.Plot.Y + 10, false, false);
        ui.Key(46); ui.Key(90, true); ui.Key(32); ui.View.Wheel(400, 400, 120, false);
        Check(ui.View.Document.ContentEquals(snapshot) && !ui.View.IsDirty, "testplay isolates editing shortcuts and pointer input");
        ui.Key(27); Check(ui.View.TestplayPauseMenuVisible && pauses == 1, "Esc pauses with a menu");
        ui.Key(112); Check(!ui.View.IsTestplaying, "F1 returns to the editor"); Near(1000, ui.View.PlayheadMs);
        Transport(1000, 6000, true, false, false, null, null); ui.Key(116);
        Transport(5000, 6000, true, true, false, null, null);
        Check(ui.View.IsTestplaying, "last catch retains its plate animation");
        Transport(5750, 6000, true, true, false, null, null);
        Check(!ui.View.IsTestplaying, "last plate animation ends testplay"); Near(1000, ui.View.PlayheadMs);
        Transport(1000, 3000, true, false, false, null, null); ui.Key(116);
        Transport(3000, 3000, true, false, false, null, null);
        Check(!ui.View.IsTestplaying, "track EOF ends testplay before trailing notes");
        Transport(1000, 6000, true, false, false, null, null); ui.Key(116); ui.View.CancelInteraction();
        Check(!ui.View.IsTestplaying && pauses == 4, "focus cancellation also stops pending playback");
        Transport(5500, 6000, true, false, false, null, null); ui.Key(116);
        Check(!ui.View.IsTestplaying, "no remaining notes does not start playback");
        ui.View.LoadDocument(new MapDocument()); ui.Key(116); Check(!ui.View.IsTestplaying, "empty map exits immediately");
        ui.View.LoadDocument(map); ui.View.StartTestplay();
        Check(ui.View.IsTestplaying, "maps without audio use a silent clock");
        clock.Advance(1025); ui.Paint();
        Check(ui.View.PlayheadMs > 0 && ui.View.IsTestplaying, "silent clock advances through gaps");
        ui.View.StopTestplay(); Near(0, ui.View.PlayheadMs);
    }

    public static void Latency()
    {
        foreach (double rate in new[] { .75, 1, 1.5 })
        {
            var timer = new ManualTime();
            var note = new ConvertedCatchObject(Guid.NewGuid(), 0, CatchObjectKind.Fruit, 1100, 256, 256, 256, 0);
            var game = new CatchTestplay([note, note with { SourceId = Guid.NewGuid(), TimeMs = 2000 }], 5, 1000);
            int caught = 0;
            var session = new CatchTestplaySession(game, new CatchTestplayClock(1000, rate, 0, false),
                1000, true, true, 37, 39, 16, timer, 5, [], _ => caught++) { UseDeviceTime = true };
            timer.Advance(50);
            session.UpdateAudio(1000 + 50 * rate, 50, 3000, true, true, false, false, 80);
            Near(1000 + 50 * rate, session.Capture().TimeMs);
            Check(caught == 0, "Future note was judged while buffering music.");
            double paused = session.TogglePause();
            timer.Advance(500); session.TogglePause();
            session.UpdateAudio(paused, 550, 3000, true, true, false, false, 90);
            Near(paused, session.Capture().TimeMs);
            timer.Advance(100);
            session.UpdateAudio(paused + 100 * rate, 650, 3000, true, true, false, false, 10);
            Near(paused + 100 * rate, session.TransportPosition);
            Check(caught == 1, "Resume must judge the note once.");
        }
#if WINDOWS
        static int Limit(TestplayLatencyMode mode, int hz) => FruitsAtelier.App.Platform.EditorWindow.FrameLimit(mode, hz);
        Check(Limit(TestplayLatencyMode.Optimal, 60) == 480 && Limit(TestplayLatencyMode.Optimal, 240) == 960 &&
            Limit(TestplayLatencyMode.Optimal, 0) == 480 && Limit(TestplayLatencyMode.PowerSaving, 144) == 288 &&
            Limit(TestplayLatencyMode.Unlimited, 120) == 0 && Limit(TestplayLatencyMode.Compatibility, 60) == 0,
            "Refresh-aware Testplay limits");
        string path = Path.GetFullPath("artifacts/tests/testplay-latency-settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Check(new LibrarySettings().TestplayLatency == TestplayLatencyMode.Optimal, "New testplay default.");
        foreach (var (legacy, display) in new[]
        {
            ("{}", false),
            ("""{"TestplayLatency":0,"LowLatencyDisplay":false}""", false),
            ("""{"TestplayLatency":3,"LowLatencyDisplay":true}""", true)
        })
        {
            File.WriteAllText(path, legacy);
            var settings = LibrarySettings.Load(path);
            Check(settings.TestplayLatency == TestplayLatencyMode.Optimal &&
                settings.LowLatencyDisplay == display, "Upgrade changed the wrong settings.");
        }
        var ui = new Ui();
        ui.View.LibrarySettings.TestplayLatency = (TestplayLatencyMode)99;
        ui.View.OpenSettings(); ui.Paint(); ui.ClickSettingsCategory("settings.testplay");
        var bounds = ui.View.TestplayLatencyBounds;
        ui.Click(bounds.X + 8, bounds.Y + 10); ui.ClickText(L.Get("testplay.optimal"));
        Check(ui.View.LibrarySettings.TestplayLatency == TestplayLatencyMode.Compatibility, "Latency draft leaked.");
        ui.View.ApplySettings(path);
        Check(LibrarySettings.Load(path).TestplayLatency == TestplayLatencyMode.Optimal, "Latency setting not persisted.");
        ui.Paint();
        ui.Click(bounds.X + 8, bounds.Y + 10); ui.ClickText(L.Get("testplay.compatibility"));
        ui.View.ApplySettings(path);
        Check(LibrarySettings.Load(path).TestplayLatency == TestplayLatencyMode.Compatibility, "Compatibility restore failed.");
        foreach (bool supported in new[] { true, false })
        {
            var timer = new ManualTime();
            var test = new Ui(timeProvider: timer);
            var map = new MapDocument { DurationMs = 10000 };
            map.Fruits.AddRange([new() { TimeMs = 3000, X = 256 }, new() { TimeMs = 5000, X = 256 }]);
            test.LoadDocument(map);
            var view = test.View;
            int live = 0, scheduled = 0, opens = 0;
            view.RequestBeginLiveOutput = () => { opens++; return supported; };
            view.RequestLiveHitsound = _ => live++;
            view.RequestScheduleHitsound = (_, _) => scheduled++;
            view.UpdateTransport(2950, 10000, true, true, false, null, null, 0, 40);
            scheduled = 0;
            view.StartTestplay();
            timer.Advance(10);
            view.UpdateTransport(2960, 10000, true, true, false, null, null, 10, 40);
            test.Paint();
            Near(supported ? 2960 : 3025, view.PlayheadMs);
            timer.Advance(41);
            view.UpdateTransport(3001, 10000, true, true, false, null, null, 51, 40);
            test.Paint();
            Check(supported ? live > 0 && scheduled == 0 : live == 0 && scheduled > 0, "Wrong catch output.");
            view.StopTestplay(true);
            Check(view.LibrarySettings.TestplayLatency == TestplayLatencyMode.Optimal, "Fallback rewrote user settings.");
            view.LibrarySettings.TestplayLatency = TestplayLatencyMode.Compatibility;
            view.StartTestplay();
            Check(opens == 1 && view.ActiveTestplayLatency == TestplayLatencyMode.Compatibility, "Compatibility opened live audio.");
            view.StopTestplay();
        }
#endif
    }

    public static void OutputBufferLead()
    {
        var clock = new ManualTime();
        var note = new ConvertedCatchObject(Guid.NewGuid(), 0, CatchObjectKind.Fruit,
            1025, 256, 256, 256, 0);
        var later = note with { SourceId = Guid.NewGuid(), TimeMs = 1500 };
        int caught = 0;
        var session = new CatchTestplaySession(new CatchTestplay([note, later], 5, 950),
            new CatchTestplayClock(950, 1, 0, false), 950, true, true,
            37, 39, 16, clock, 5, [], _ => caught++);
        session.UpdateAudio(950, 0, 2000, true, true, false, false, 40);
        clock.Advance(10);
        session.UpdateAudio(960, 10, 2000, true, true, false, false, 40);
        Check(caught == 1 && session.Capture().TimeMs >= 1025,
            "testplay judges ahead by the measured output buffer lead");
        Near(960, session.TransportPosition);
        Near(960, session.TogglePause());
        clock.Advance(1000);
        session.TogglePause();
        session.UpdateAudio(960, 1010, 2000, true, true, false, false, 40);
        Check(session.Capture().TimeMs < 1035, "resume waits for the device to move beyond its seek position");
        clock.Advance(10);
        session.UpdateAudio(970, 1020, 2000, true, true, false, false, 40);
        Check(session.Capture().TimeMs >= 1035 && session.Capture().TimeMs < 1045,
            "resume applies the output lead once");
    }

    public static void InputBetweenFrames()
    {
        var clock = new ManualTime();
        var ui = new Ui(timeProvider: clock);
        var map = new MapDocument();
        map.Fruits.Add(new Fruit { TimeMs = 10000, X = 0 });
        ui.LoadDocument(map);
        ui.View.UpdateTransport(1000, 20000, true, true, false, null, null);
        ui.View.StartTestplay();
        clock.Advance(2.5); ui.View.KeyDown(39, false, false);
        clock.Advance(2.75); ui.View.KeyUp(39);
        Near(257.375, ui.View.TestplayCatcherX);
        clock.Advance(1); ui.View.KeyDown(37, false, false);
        clock.Advance(2); ui.View.KeyDown(16, false, false);
        clock.Advance(1.25); ui.View.KeyUp(37); ui.View.KeyUp(16);
        Near(255.125, ui.View.TestplayCatcherX);
        clock.Advance(2.5); ui.Paint(); Near(255.125, ui.View.TestplayCatcherX);
        Check(ui.View.PlayheadMs > 1010, "render clock advances without a fresh audio snapshot");
        ui.View.UpdateTransport(1000, 20000, true, true, false, null, null);
        double before = ui.View.PlayheadMs;
        ui.View.KeyDown(39, false, false);
        clock.Advance(1); ui.View.KeyUp(39);
        Near(255.625, ui.View.TestplayCatcherX);
        Check(ui.View.PlayheadMs > before, "repeated audio position cannot freeze the input clock");
        ui.View.StopTestplay();

        foreach (double rate in new[] { .25, .5, 1 })
        {
            var interpolation = new CatchTestplayClock(1000, rate, 0, false);
            Near(1000 + 7.5 * rate, interpolation.At(7.5));
            interpolation.Synchronize(1000 + 10 * rate, 10, 13);
            Near(1000 + 13 * rate, interpolation.At(13));
            Near(1000 + 14 * rate, interpolation.At(14));
            interpolation.Synchronize(1000 + 10 * rate, 10, 16);
            Near(1000 + 17 * rate, interpolation.At(17));
        }
        var pending = new CatchTestplayClock(1000, 1, 0, true);
        pending.Synchronize(1000, 0, 150); Near(1000, pending.At(150));
        pending.Synchronize(1005, 155, 157); Near(1007, pending.At(157));
        Near(1008, pending.At(158));
        Near(1105, pending.At(1000));
        pending.Synchronize(1100, 1000, 1000);
        Check(pending.At(1001) >= 1105 && pending.At(1001) < 1110, "device recovery keeps time monotonic without running through a stall");
    }

    public static void MissedObjectsFall()
    {
        string previousLanguage = L.Language;
        try
        {
            foreach (string language in L.AvailableLanguages)
            {
                L.SetLanguage(language);
                var clock = new ManualTime();
                var ui = new Ui(timeProvider: clock);
                var map = new MapDocument { CircleSize = 5 };
                map.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 256 }, new Fruit { TimeMs = 1100, X = 100 }]);
                ui.LoadDocument(map);
                ui.View.UpdateTransport(1000, 5000, true, true, false, null, null);
                ui.View.StartTestplay(); ui.Paint();
                void Advance(double milliseconds)
                {
                    clock.Advance(milliseconds);
                    ui.View.UpdateTransport(1000 + clock.GetElapsedTime(0, clock.GetTimestamp()).TotalMilliseconds, 5000, true, true, false, null, null);
                    ui.Paint();
                }
                Check(ui.View.TestplayCombo == 1, "exact start is judged");
                var combo = ui.Canvas.Texts.Single(t => t.Value == "1");
                var plate = ui.Canvas.Fills.Last(f => f.Bounds.Height < 20 && f.Bounds.Width > 20).Bounds;
                Check(combo.Y < plate.Y && combo.Y + 32 < ui.Canvas.Clips.Last().Bottom, "combo stays above the catcher and within the playfield");
                float noteRadius = ui.Canvas.Circles.Where(c => c.Color == 0xFFFFFF && c.Filled).Max(c => c.Radius);
                Check(ui.Canvas.Circles.Count(c => c.Color == 0xFFFFFF && c.Filled && c.Radius == noteRadius) == 1, "caught notes move into the smaller plate stack");
                Advance(100);
                Check(ui.View.IsTestplaying && ui.View.TestplayCombo == 0, "last miss remains visible after judgement");
                var atLine = ui.Canvas.Circles.Single(c => c.Color == 0xFFFFFF && c.Filled && c.Radius == noteRadius);
                Advance(50);
                var falling = ui.Canvas.Circles.Single(c => c.Color == 0xFFFFFF && c.Filled && c.Radius == noteRadius);
                Check(falling.Y > atLine.Y && falling.Opacity < atLine.Opacity && falling.Opacity > 0, "miss passes through catch line and fades as it falls");
                Near(atLine.X, falling.X);
                Advance(199); Check(ui.View.IsTestplaying, "miss lifetime is retained");
                Advance(1); Check(ui.View.IsTestplaying, "plate continues after missed note fades");
                Advance(500); Check(!ui.View.IsTestplaying, "completion waits for plate drop animation");
            }
        }
        finally { L.SetLanguage(previousLanguage); }
    }

    public static void Bindings()
    {
        var clock = new ManualTime();
        var ui = new Ui(timeProvider: clock);
        string folder = Path.GetFullPath("artifacts/testplay-settings");
        var settings = new LibrarySettings { Workspace = folder, TestplayLeftKey = 65, TestplayRightKey = 68,
            TestplayDashKey = 32, TestplayStartupDelaySeconds = 0 };
        string path = Path.Combine(folder, "settings.json");
        settings.Save(path); var loaded = LibrarySettings.Load(path);
        Check(loaded.TestplayLeftKey == 65 && loaded.TestplayRightKey == 68 && loaded.TestplayDashKey == 32, "bindings persist");
        var old = System.Text.Json.JsonSerializer.Deserialize<LibrarySettings>("{}")!;
        Check(old.TestplayLeftKey == 37 && old.TestplayRightKey == 39 && old.TestplayDashKey == 16, "old settings get defaults");
        ui.View.InitializeLibrary(true, loaded); ui.Paint(); ui.ClickText(L.Get("library.settings")); ui.ClickText(L.Get("settings.testplay"));
        ui.ClickText("A"); ui.Key(68); ui.Paint();
        ui.ClickText(L.Get("shortcuts.useBinding"));
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("shortcuts.conflictTitle")), "conflicting binding requires explicit confirmation");
        ui.ClickText(L.Get("shortcuts.cancel"));
        Check(!ui.View.CapturingShortcut, "Cancel closes recording without applying a binding");
        ui.Key(27);
        ui.View.CloseLibrary(); ui.View.LoadDocument(DemoMap.Create()); ui.View.UpdateTransport(1500, 20000, true, true, false, null, null);
        ui.View.StartTestplay(); ui.View.KeyDown(68, false, false); ui.View.KeyDown(32, false, false);
        clock.Advance(100);
        ui.View.UpdateTransport(1600, 20000, true, true, false, null, null); Near(356, ui.View.TestplayCatcherX);
        ui.View.StopTestplay();
    }

    public static void ExtendedBindings()
    {
        (int Key, string Name)[] keys = [
            (186, ";"), (222, "'"), (219, "["), (221, "]"), (187, "="), (188, ","), (189, "-"),
            (190, "."), (191, "/"), (192, "`"), (220, "\\"), (223, "OEM 8"), (226, "OEM 102"),
            (8, "Backspace"), (12, "Clear"), (13, "Enter"), (17, OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl"), (18, OperatingSystem.IsMacOS() ? "Option" : "Alt"), (20, "Caps Lock"),
            (33, "Page Up"), (34, "Page Down"), (35, "End"), (36, "Home"), (45, "Insert"), (46, "Delete"),
            (106, "Num *"), (107, "Num +"), (108, "Num Separator"), (109, "Num -"), (110, "Num ."),
            (111, "Num /"), (144, "Num Lock"), (145, "Scroll Lock")];
        keys = keys.Concat(Enumerable.Range(96, 10).Select(k => (k, $"Num {k - 96}")))
            .Concat(Enumerable.Range(115, 21).Where(k => k != 123).Select(k => (k, $"F{k - 111}"))).ToArray();
        string folder = Path.GetFullPath("artifacts/testplay-extended-settings");
        var ui = new Ui(); ui.View.InitializeLibrary(true, new LibrarySettings { Workspace = folder });
        ui.Paint(); ui.ClickText(L.Get("library.settings")); ui.ClickText(L.Get("settings.testplay"));
        ui.ClickText(L.Get("settings.shortcuts"));
        var begin = typeof(FruitsAtelier.App.Editor.EditorView).GetMethod("BeginShortcutCapture",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var commands = FruitsAtelier.App.Editor.EditorView.ShortcutCommands.Where(c => !c.Lazer
            && c.Scope == FruitsAtelier.App.Editor.EditorView.ShortcutScope.Testplay && c.Group == "movement").ToArray();
        keys = keys.Concat(new[] { (9, "Tab"), (27, "Esc"), (112, "F1"), (113, "F2"), (114, "F3"), (123, "F12") }).ToArray();
        foreach (var (key, name) in keys)
        foreach (var command in commands)
        {
            begin.Invoke(ui.View, [command, 0]); ui.Paint();
            Check(ui.View.CapturingShortcut, "binding field starts chord capture");
            ui.Key(key); ui.View.KeyUp(key); ui.Paint();
            Check(ui.View.CapturingShortcut && ui.Canvas.Texts.Any(t => t.Value == name), $"{name} records without executing");
            ui.ClickText(L.Get("shortcuts.useBinding"));
            if (ui.Canvas.Texts.Any(t => t.Value == L.Get("shortcuts.conflictTitle"))) ui.ClickText(L.Get("shortcuts.replace"));
            Check(ui.View.CommandBindings(command, true).Any(b => b.Same(ShortcutBinding.From(key))), "captured key belongs to selected action");
            string path = Path.Combine(folder, "settings.json"); ui.View.ApplySettings(path); ui.Paint();
            Check(LibrarySettings.Load(path).ShortcutBindings[command.StorageKey].Any(b => b.Same(ShortcutBinding.From(key))), "binding persists");
        }
        begin.Invoke(ui.View, [commands[0], 0]); ui.Paint();
        foreach (int key in new[] { 0, 255 }) { ui.Key(key); ui.View.KeyUp(key); }
        Check(ui.View.CapturingShortcut, "invalid key codes leave capture pending");
        ui.ClickText(L.Get("shortcuts.cancel"));
    }

    public static void ComboAndTrails()
    {
        var clock = new ManualTime();
        var ui = new Ui(timeProvider: clock);
        var map = new MapDocument();
        map.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 256 }, new Fruit { TimeMs = 3000, X = 256 },
            new Fruit { TimeMs = 4000, X = 0 }, new Fruit { TimeMs = 10000, X = 256 }]);
        ui.LoadDocument(map); ui.View.StartTestplay(); ui.Paint();
        Check(ui.Canvas.Texts.All(t => !int.TryParse(t.Value, out _)), "testplay starts without a combo counter");
        clock.Advance(2000); ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == "1") && ui.Canvas.Texts.All(t => !t.Value.EndsWith('x') || !int.TryParse(t.Value[..^1], out _)),
            "legacy combo uses digits without a multiplier suffix");
        clock.Advance(400); ui.Paint();
        Check(ui.Canvas.Texts.Count(t => t.Value == "1") == 1, "burst fades while main counter remains");
        clock.Advance(901); ui.Paint();
        Check(ui.Canvas.Texts.All(t => !int.TryParse(t.Value, out _)), "idle combo fades after 1300 ms");
        clock.Advance(699); ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == "1") && ui.Canvas.Texts.Any(t => t.Value == "2"), "new burst overlays previous counter for first 250 ms");
        clock.Advance(1000); ui.Paint();
        Check(ui.View.TestplayCombo == 0 && ui.Canvas.Texts.Any(t => t.Value == "2"), "miss begins rolling down from the previous combo");
        clock.Advance(401); ui.Paint();
        Check(ui.Canvas.Texts.All(t => !int.TryParse(t.Value, out _)), "broken combo fades after 400 ms");

        ConvertedCatchObject Note(double time, double x) => new(Guid.NewGuid(), 0, CatchObjectKind.Fruit, time, x, x, x, 0);
        var game = new CatchTestplay([Note(100, 306), Note(200, 506), Note(5000, 0)], 5, 0);
        game.Advance(96, false, true, true);
        Check(game.Trails.Count == 7 && game.Trails.All(t => !t.Hyper && !t.AfterImage && !t.FacingLeft), "dash samples right-facing history every 16 ms");
        var coarse = game.Trails.ToArray();
        var fine = new CatchTestplay([Note(5000, 0)], 5, 0);
        for (int i = 0; i <= 96; i++) fine.Advance(i, false, true, true);
        Check(coarse.SequenceEqual(fine.Trails), "trail positions do not depend on render frequency");
        var hyper = new CatchTestplay([Note(100, 256), Note(200, 456), Note(5000, 0)], 5, 0);
        hyper.Advance(100, false, false, false);
        Check(hyper.Trails.Count(t => t.AfterImage) == 1, "hyper onset creates one afterimage");
        hyper.Advance(140, false, true, true);
        Check(hyper.Trails.Any(t => t.Hyper && !t.AfterImage), "hyperdash creates coloured trail entries");
        hyper.Advance(160, true, false, true);
        Check(hyper.Trails.Any(t => t.FacingLeft) && hyper.Trails.Any(t => !t.FacingLeft), "turning preserves historical sprite directions");
        game.Advance(900, false, false, false);
        Check(game.Trails.Count == 0, "ordinary dash trails expire after 800 ms");

        foreach (double cs in new[] { 3d, 7 })
        {
            var shared = new Ui(timeProvider: new ManualTime());
            var document = new MapDocument { CircleSize = cs };
            document.Fruits.Add(new Fruit { TimeMs = 10000, X = 256 });
            shared.LoadDocument(document); shared.OpenPreview(); shared.Paint();
            double[] previewBody = Body();
            shared.View.StartTestplay(); shared.Paint();
            double[] liveBody = Body();
            Check(previewBody.Length == liveBody.Length, "preview and testplay use the same fallback body parts");
            for (int i = 0; i < previewBody.Length; i++) Near(previewBody[i], liveBody[i]);
            double[] Body()
            {
                var plate = shared.Canvas.Fills.Single(f => f.Color == 0xB5C9D0).Bounds;
                var head = shared.Canvas.Circles.Single(c => c.Color == 0xB5C9D0);
                var lines = shared.Canvas.Lines.Where(l => l.Color == 0xB5C9D0).ToArray();
                Check(lines.Length == 6, "default catcher includes arms, body and legs");
                double center = plate.X + plate.Width / 2;
                return new[] { (head.X - center) / plate.Width, (head.Y - plate.Y) / plate.Width, (double)head.Radius / plate.Width }
                    .Concat(lines.SelectMany(l => new[] { (l.X1 - center) / plate.Width, (l.Y1 - plate.Y) / plate.Width,
                        (l.X2 - center) / plate.Width, (l.Y2 - plate.Y) / plate.Width })).ToArray();
            }
        }
    }

    public static void TemporaryApproachRate()
    {
        var ui = new Ui(timeProvider: new ManualTime());
        var map = new MapDocument { ApproachRate = 10 };
        map.Fruits.Add(new() { TimeMs = 5000, X = 256 });
        var other = new MapDocument { ApproachRate = 7 };
        other.Fruits.Add(new() { TimeMs = 5000, X = 256 });
        var project = BeatmapProject.FromDocuments([map, other]);
        ui.View.LoadProject(project); ui.PaintUntilReady();
        var original = ui.View.Document.DeepClone();
        ui.View.StartTestplay();
        ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.approachRate", 10d) && t.Color == 0xFFFFFF), "Base AR is not white");
        ui.Key(189, ctrl: true); ui.View.KeyUp(189);
        Near(9.9, ui.View.TestplayApproachRate);
        ui.Key(109, ctrl: true); ui.View.KeyUp(109);
        Near(9.8, ui.View.TestplayApproachRate);
        ui.Key(187, ctrl: true, shift: true); ui.View.KeyUp(187);
        Near(9.9, ui.View.TestplayApproachRate);
        ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.approachRate", 9.9) && t.Color == 0xFFAA55), "Live AR display missing");
        ui.Key(82, ctrl: true); ui.View.KeyUp(82);
        Near(9.9, ui.View.TestplayApproachRate);
        ui.Key(107, ctrl: true); ui.View.KeyUp(107);
        ui.Key(107, ctrl: true); ui.View.KeyUp(107);
        Near(10, ui.View.TestplayApproachRate);
        ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("testplay.approachRate", 10d) && t.Color == 0xFFFFFF), "Restored AR is not white");
        for (int i = 0; i < 110; i++) { ui.Key(109, ctrl: true); ui.View.KeyUp(109); }
        Near(0, ui.View.TestplayApproachRate);
        Check(original.ContentEquals(ui.View.Document) && !ui.View.IsDirty, "Temporary AR modified content");
        ui.View.StopTestplay();
        Near(0, ui.View.TestplayApproachRate);
        ui.View.StartTestplay(); Near(0, ui.View.TestplayApproachRate);
        ui.View.StopTestplay();
        Check(ui.View.SwitchDifficulty(1), "Cannot switch testplay difficulty"); ui.PaintUntilReady();
        ui.View.StartTestplay(); Near(7, ui.View.TestplayApproachRate);
        ui.Key(107, ctrl: true); ui.View.KeyUp(107); Near(7.1, ui.View.TestplayApproachRate);
        ui.View.StopTestplay();
        Check(ui.View.SwitchDifficulty(0), "Cannot return to testplay difficulty"); ui.PaintUntilReady();
        ui.View.StartTestplay(); Near(0, ui.View.TestplayApproachRate); ui.View.StopTestplay();
        ui.View.LoadProject(project); ui.PaintUntilReady();
        ui.View.StartTestplay(); Near(0, ui.View.TestplayApproachRate); ui.View.StopTestplay();
        Check(ui.View.SwitchDifficulty(1), "Cannot return to second difficulty"); ui.PaintUntilReady();
        ui.View.StartTestplay(); Near(7.1, ui.View.TestplayApproachRate); ui.View.StopTestplay();
        var fresh = new Ui(timeProvider: new ManualTime()); fresh.LoadDocument(map);
        fresh.View.StartTestplay(); Near(10, fresh.View.TestplayApproachRate); fresh.View.StopTestplay();
    }

    private sealed class ManualTime : TimeProvider
    {
        private double time, audio;
        public override long TimestampFrequency => 1_000_000;
        public override long GetTimestamp() => (long)(time * 1000);
        public void Advance(double milliseconds) => time += milliseconds;
        public void AudioPosition(double position) { Advance(Math.Max(0, position - audio)); audio = position; }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Near(double expected, double actual) => Check(Math.Abs(expected - actual) < .001, $"Expected {expected}, got {actual}");
}
