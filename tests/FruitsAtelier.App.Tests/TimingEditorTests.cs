using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class TimingEditorTests
{
    public static void Run()
    {
        string language = L.Language;
        try
        {
            foreach (string lang in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(lang);
                ResnapGreens();
                KiaiSelection();
                UnchangedBpm();
                SliderTickRate();
                FloatingWindow();
                FloatingResize();
                Scrollbar();
                Scrollbar(halfSize: true);
                BatchAndMarkers();
                MatchingDifficulties();
                SharedSliderTiming();
                var map = Map(); var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(980, 620);
                ui.View.UpdateTransport(0, 10000, true, false, false, null, null); ui.Paint();
                ui.Key(117); Check(ui.View.TimingSetupVisible, "F6 opens timing setup");
                Set(ui, "bpm", "150"); Check(ui.View.Document.ContentEquals(map), "Draft does not mutate live map");
                ui.Key(27); Check(!ui.View.TimingSetupVisible && ui.View.Document.ContentEquals(map), "Escape cancels whole draft");
                ui.Key(117); ui.Key('A', true); ui.Key(46); ui.Key(13);
                Check(ui.View.Document.TimingPoints.Count == 1 && !ui.View.IsDirty, "First red survives multi-delete; unchanged confirm is clean");
                ui.View.UpdateTransport(750.9, 10000, true, false, false, null, null);
                ui.Key('P', ctrl: true);
                Check(ui.View.TimingFields.Single(f => f.Key == "offset").Value == "750", "Red creation truncates fractional milliseconds");
                ui.Key(13);
                Check(ui.View.Document.TimingPoints.Any(p => p.Uninherited && p.TimeMs == 750), "Integer red offset commits to the document");
                var redSaved = ui.View.Document.DeepClone();
                Check(ProjectSerializer.Read(ProjectSerializer.Serialize(redSaved)).ContentEquals(redSaved)
                    && OsuBeatmapWriter.Serialize(redSaved).ReadBack.TimingPoints.Any(p => p.Uninherited && p.TimeMs == 750),
                    "New red offset persists in project and osu formats");
                ui.Key('Z', ctrl: true); Check(ui.View.Document.ContentEquals(map), "Red creation undoes as one edit");
                ui.Key('Y', ctrl: true); Check(ui.View.Document.ContentEquals(redSaved), "Red creation redo retains the integer offset");
                ui.Key('Z', ctrl: true);
                ui.View.UpdateTransport(1000.9, 10000, true, false, false, null, null);
                ui.Key('P', ctrl: true, shift: true); Check(ui.View.TimingSetupVisible, "Green shortcut opens setup");
                Check(ui.View.TimingFields.Any(f => f.Key == "volume"), "Green shortcut opens Audio");
                var timingTab = ui.Canvas.Texts.Single(t => t.Value == L.Get("timing.timing")
                    && t.Y >= ui.View.TimingSetupBounds.Y + 52 && t.Y <= ui.View.TimingSetupBounds.Y + 82);
                ui.Click(timingTab.X + 4, timingTab.Y + 5);
                Check(ui.View.TimingFields.All(f => f.Key is "offset" or "shift"), "Green timing page exposes offset and batch shift");
                Check(ui.View.TimingFields.Single(f => f.Key == "offset").Value == "1000", "Green creation truncates fractional milliseconds");
                ui.ClickText(L.Get("timing.audio")); Set(ui, "volume", "35");
                Check(ui.View.TimingFields.All(f => f.Key != "index"), "Default sample index is read-only");
                ui.ClickText(L.Get("timing.custom")); Set(ui, "index", "2");
                ui.ClickText(L.Get("timing.drum"));
                var samples = new List<Hitsound>(); ui.View.RequestAuditionHitsound = samples.Add;
                foreach (string name in new[] { "hitnormal", "hitfinish", "hitwhistle", "hitclap" }) ClickProperty(ui, L.Get($"timing.{name}"));
                Check(samples.Select(s => s.Name).SequenceEqual(new[] { "hitnormal", "hitfinish", "hitwhistle", "hitclap" }) && samples.All(s => s.SampleSet == 3 && Math.Abs(s.Volume - .35f) < .001), "Audition buttons resolve the selected bank and volume independently");
                ui.ClickText(L.Get("timing.custom1")); Check(ui.View.TimingFields.All(f => f.Key != "index"), "Custom 1 locks numeric sample index");
                ui.ClickText(L.Get("timing.custom"));

                Check(ui.View.TimingFields.All(f => f.Bounds.Bottom <= ui.View.TimingSetupBounds.Bottom - 188), "Audio inputs fit narrow window above apply options");
                ui.ClickText(L.Get("timing.style")); ClickProperty(ui, L.Get("timing.kiai"));
                string copied = ""; ui.View.RequestCopyText = text => copied = text;
                ui.Key('C', ctrl: true); Check(copied.Contains(",3,2,35,0,1"), "Clipboard includes edited samples, volume and Kiai");
                ui.Key(13);
                var green = ui.View.Document.TimingPoints.Single(p => !p.Uninherited);
                Check(green.TimeMs == 1000 && green.BeatLengthMs == -100 && green.Volume == 35 && green.Effects == 1, "All tabs commit together");
                var saved = ui.View.Document.DeepClone();
                ui.Key('Z', ctrl: true); Check(ui.View.Document.ContentEquals(map), "One undo restores before dialog");
                ui.Key('Y', ctrl: true); Check(ui.View.Document.ContentEquals(saved), "Redo restores entire edit");
                ui.Key('I', ctrl: true); Check(ui.View.Document.TimingPoints.Count == 1, "Ctrl+I deletes current timing section");
                ui.Key('Z', ctrl: true);
                ui.Key(117); ui.Key('A', ctrl: true); ui.Key('C', ctrl: true);
                int session = ui.View.TimingInputSession;
                ui.View.PasteTimingText("broken", session); Check(ui.View.TimingSetupVisible, "Invalid paste leaves dialog open");
                ui.Key(27); ui.View.PasteTimingText(copied, session); Check(ui.View.Document.ContentEquals(saved), "Delayed clipboard cannot change closed dialog");
                ui.ClickText(L.Get("timing.detailsPanel") + " ▾"); ui.ClickText(L.Get("timing.panel"));
                Check(ui.View.TimingPageVisible, "Panel dropdown enters timing mode");
                Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("timing.waveform")) && !ui.Canvas.Circles.Any(c => c.Color == 0xFFFFFF), "Timing panel replaces notes with audio view");
                Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("timing.panel") + " ▾"), "Timing panel retains its switcher");
                Set(ui, "page.bpm", "180"); Check(Math.Abs(TimingMap.At(ui.View.Document, 0).BeatLengthMs - 60000d / 180) < .001, "Timing page edits BPM");
                var bpmField = ui.View.TimingFields.Single(f => f.Key == "page.bpm").Bounds;
                ui.Click(bpmField.X + 8, bpmField.Y + 8); ui.Key('A', ctrl: true); ui.Type("160");
                ui.Click(bpmField.Right + 12, bpmField.Y + 8);
                Check(Math.Abs(60000 / TimingMap.At(ui.View.Document, 0).BeatLengthMs - 161) < .001, "Stepper uses newly committed input");
                ui.Key(112); Check(!ui.View.TimingPageVisible, "F1 returns to compose");
                var beforeReset = ui.View.Document.DeepClone();
                ui.ClickText(L.Get("timeline.timingMenu")); ui.ClickText(L.Get("timing.reset")); ui.Key(13);
                Check(ui.View.TimingPageVisible && ui.View.Document.TimingPoints.All(p => !p.Uninherited), "Reset clears current red and enters timing page");
                Set(ui, "page.bpm", "145");
                Check(ui.View.Document.TimingPoints.Count(p => p.Uninherited) == 1, "Entering BPM restores reset section");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                Check(ui.View.Document.ContentEquals(beforeReset), "Reset and replacement undo independently");
                var beforePrecision = ui.View.Document.DeepClone();
                Set(ui, "page.bpm", "137.696");
                Check(Math.Abs(60000 / TimingEditing.Current(ui.View.Document, ui.View.PlayheadMs, true)!.BeatLengthMs - 137.7) < 1e-8,
                    "Timing page commits BPM rounded to two decimal places");
                Set(ui, "page.offset", "7822.261429");
                Check(ui.View.Document.TimingPoints.Any(p => p.Uninherited && p.TimeMs == 7822),
                    "Timing page commits an integer offset");
                ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
                Check(ui.View.Document.ContentEquals(beforePrecision), "Precision-limited timing edits remain undoable");
            }
        }
        finally { L.SetLanguage(language); }
    }

    private static void ResnapGreens()
    {
        var map = Map();
        map.TimingPoints.AddRange(TimingEditing.Parse("""
            117,-100,4,2,1,30,0,1
            258,-100,4,3,2,75,0,8
            500,-100,4,2,1,60,0,0
            508,-100,4,2,1,40,0,0
            """));
        SongSetup.Set(map, "Editor", "Bookmarks", "117,258");
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(980, 620); ui.SetSnapDivisor(4);
        var before = ui.View.Document.DeepClone();
        var expected = before.DeepClone();
        expected.TimingPoints[1].TimeMs = 125;
        expected.TimingPoints[2].TimeMs = 250;
        string resnap = L.Get("timing.resnapSelectedGreens", 4);
        string result = L.Get("timing.greenResnapResult", 2, 1);
        ui.Key(117); ui.ClickText(L.Get("timing.green")); ui.Key('A', ctrl: true);
        ui.ClickText(resnap);
        Check(ui.View.Document.ContentEquals(before) && ui.Canvas.Texts.Any(t => t.Value == result),
            "F6 resnaps a filtered selection in the draft and reports conflicts");
        ui.ClickText(resnap); ui.Key('Z', ctrl: true); ui.Key(13);
        Check(!ui.View.IsDirty && ui.View.Document.ContentEquals(before), "A repeated resnap adds no draft history");
        ui.Key(117); ui.Key('A', ctrl: true); ui.ClickText(resnap);
        ui.Key('Z', ctrl: true); ui.Key('Y', ctrl: true); ui.Key(13);
        Check(ui.View.Document.ContentEquals(expected), "Mixed selection resnaps only greens and preserves samples, effects, notes and bookmarks");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.ContentEquals(before), "One undo restores the complete timing draft");
        ui.ClickText(L.Get("timeline.timingMenu")); ui.ClickText(L.Get("timing.resnapAllGreens"));
        Check(ui.View.StatusMessage == result && ui.View.Document.ContentEquals(expected), "Timing menu matches the F6 green selection");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.ContentEquals(before), "All green lines undo together");

        ui.View.UpdateTransport(0, 10000, true, false, false, null, null);
        ui.Key(117); Set(ui, "bpm", "150"); ui.ClickText(L.Get("timing.green")); ui.Key(36);
        ui.ClickText(resnap);
        Check(ui.View.TimingFields.Single(f => f.Key == "offset").Value == "100", "Selected green uses the pending red BPM");
        ui.Key(27);
        Check(ui.View.Document.ContentEquals(before), "Cancel discards both the red change and the selected resnap");

        ui.Key(117); ui.ClickText(L.Get("timing.green")); ui.Key(36);
        var window = ui.View.TimingSetupBounds;
        ui.Click(window.X + 28 + 284f / 12, window.Bottom - 56);
        ui.ClickText(L.Get("timing.resnapSelectedGreens", 2)); ui.Key(13);
        expected = before.DeepClone();
        expected.TimingPoints[1].TimeMs = 0;
        Check(ui.View.Document.ContentEquals(expected), "F6 uses its own subdivision and preserves unselected green lines");
    }

    private static void KiaiSelection()
    {
        foreach (bool showSv in new[] { false, true })
        foreach (bool mixed in new[] { false, true })
        {
            var map = Map();
            map.TimingPoints[0].Effects = 8;
            if (mixed) map.TimingPoints.Add(new TimingPoint
            {
                TimeMs = 1000, BeatLengthMs = -100, Uninherited = false,
                SampleSet = 2, Volume = 35, Effects = 8, SourceOrder = 1
            });
            var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(1440, 900);
            ui.Key(117);
            if (showSv) ClickProperty(ui, L.Get("timing.showSv"));
            ui.Key('A', ctrl: true); ui.ClickText(L.Get("timing.style"));
            string copied = ""; ui.View.RequestCopyText = text => copied = text;
            void AssertDraft(int effects)
            {
                ui.Key('C', ctrl: true);
                var points = TimingEditing.Parse(copied);
                Check(points.Length == map.TimingPoints.Count && points.All(p => p.Effects == effects),
                    "Kiai edits selected red/green rows without adding points or changing other effects");
            }
            ClickProperty(ui, L.Get("timing.kiai")); AssertDraft(9);
            Check(ui.View.Document.ContentEquals(map), "Kiai draft preserves live content");
            ui.Key('Z', ctrl: true); AssertDraft(8);
            ui.Key('Y', ctrl: true); AssertDraft(9);
            ClickProperty(ui, L.Get("timing.kiai")); AssertDraft(8);
            ClickProperty(ui, L.Get("timing.kiai")); ui.Key(13);
            var expected = map.DeepClone();
            foreach (var point in expected.TimingPoints) { point.Effects = 9; point.OriginalLine = null; }
            Check(ui.View.Document.ContentEquals(expected), "Kiai commit preserves timing types and all other content");
            var saved = ui.View.Document.DeepClone();
            Check(ProjectSerializer.Read(ProjectSerializer.Serialize(saved)).ContentEquals(saved), "Kiai survives project roundtrip");
            var exported = OsuBeatmapWriter.Serialize(saved).ReadBack.TimingPoints;
            Check(exported.Count == saved.TimingPoints.Count && exported.All(p => p.Effects == 9)
                && exported[0].Uninherited, "Red Kiai survives osu export without an extra green point");
            ui.Key('Z', ctrl: true); Check(ui.View.Document.ContentEquals(map), "Kiai commit undoes atomically");
            ui.Key('Y', ctrl: true); Check(ui.View.Document.ContentEquals(saved), "Kiai commit redoes atomically");
        }
    }

    private static void UnchangedBpm()
    {
        var map = Map();
        map.BeatLengthMs = map.TimingPoints[0].BeatLengthMs = 434.782608695652;
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(1440, 900);
        ui.Key(114);
        var before = ui.View.Document.DeepClone();
        var field = ui.View.TimingFields.Single(f => f.Key == "page.bpm");
        ui.Click(field.Bounds.X + 8, field.Bounds.Y + 8); ui.Key(9);
        Check(!ui.View.IsDirty && ui.View.Document.ContentEquals(before), "Tabbing out of an unchanged BPM preserves exact timing");
        ui.Key(27);
        Set(ui, "page.bpm", "138.00");
        Check(!ui.View.IsDirty && ui.View.Document.ContentEquals(before), "Equivalent BPM spelling does not replace imported precision");
        ui.Key(117);
        field = ui.View.TimingFields.Single(f => f.Key == "bpm");
        ui.Click(field.Bounds.X + 8, field.Bounds.Y + 8); ui.Key(9); ui.Key(13);
        Check(!ui.View.IsDirty && ui.View.Document.ContentEquals(before), "Unchanged setup input and confirmation preserve timing");
    }

    private static void SliderTickRate()
    {
        var ui = new Ui(false); ui.LoadDocument(Map()); ui.Key(114);
        var field = ui.View.TimingFields.Single(f => f.Key == "page.tickRate").Bounds;
        void Left() => ui.Click(field.X - 12, field.Y + 8);
        void Right() => ui.Click(field.Right + 12, field.Y + 8);

        Left();
        Check(ui.View.Document.SliderTickRate == .5 && ui.View.TimingFields.Single(f => f.Key == "page.tickRate").Value == "0.5",
            "The left arrow steps from 1 to 0.5");
        Check(ProjectSerializer.Read(ProjectSerializer.Serialize(ui.View.Document)).SliderTickRate == .5
            && OsuBeatmapWriter.Serialize(ui.View.Document).ReadBack.SliderTickRate == .5, "Half rate survives project and osu round trips");
        Left();
        Check(ui.View.Document.SliderTickRate == .5, "The left arrow stops at 0.5");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.SliderTickRate == 1 && !ui.View.IsDirty, "One undo restores the initial tick rate");
        ui.Key('Y', ctrl: true);
        for (int rate = 1; rate <= 8; rate++)
        {
            Right();
            Check(ui.View.Document.SliderTickRate == rate, $"The right arrow reaches {rate}");
        }
        Right();
        Check(ui.View.Document.SliderTickRate == 8, "The right arrow stops at 8");
        Set(ui, "page.tickRate", "0.5");
        Check(ui.View.Document.SliderTickRate == .5, "Typing 0.5 sets the minimum tick rate");
        foreach (string invalid in new[] { "0.75", "1.5" })
        {
            Set(ui, "page.tickRate", invalid);
            Check(ui.View.Document.SliderTickRate == .5 && ui.Canvas.Texts.Any(t => t.Value == L.Get("timing.range")),
                "Other fractional tick rates are rejected");
            ui.Key(27);
        }
    }

    private static void FloatingResize()
    {
        for (int corner = 1; corner <= 4; corner++)
        {
            var ui = new Ui(false); ui.LoadDocument(Map()); ui.Resize(1440, 900); ui.Key(117);
            var start = ui.View.TimingSetupBounds;
            bool left = corner is 1 or 3, top = corner is 1 or 2;
            float x = left ? start.X + 2 : start.Right - 2, y = top ? start.Y + 2 : start.Bottom - 2;
            ui.View.PointerMove(x, y, false, false); ui.Paint();
            Check(ui.View.FloatingPanelResizeCursor == corner, "Each Timing corner exposes its resize cursor");
            ui.View.PointerDown(x, y, 0, false, false);
            float targetX = x + (left ? 1000 : -1000), targetY = y + (top ? 680 : -680);
            ui.View.PointerMove(targetX, targetY, false, false); ui.Paint();
            ui.View.PointerUp(targetX, targetY, 0); ui.Paint();
            var small = ui.View.TimingSetupBounds;
            Check(Math.Abs(small.Width - start.Width * .5f) < .01 && Math.Abs(small.Height - start.Height * .5f) < .01,
                "Every corner stops at half the original width and height");
            Check(Math.Abs((left ? small.Right : small.X) - (left ? start.Right : start.X)) < .01
                && Math.Abs((top ? small.Bottom : small.Y) - (top ? start.Bottom : start.Y)) < .01,
                "Resizing anchors the opposite corner");
            Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("timing.title") && Math.Abs(t.Size - 9.5f) < .01),
                "Timing text scales with its window");
            Set(ui, "bpm", "150");
            ui.ClickText(L.Get("timing.audio"));
            var volume = ui.View.TimingFields.Single(f => f.Key == "volume").Bounds;
            var slider = ui.Canvas.Lines.Single(l => Math.Abs(l.Y1 - volume.Y - 7.5f) < .01 && l.Width == 2
                && l.X1 > small.X && l.X2 < volume.X);
            float volumeX = slider.X1 + (slider.X2 - slider.X1) * .25f;
            ui.View.PointerDown(volumeX + 10, slider.Y1, 0, false, false); ui.Paint();
            ui.View.PointerMove(volumeX, slider.Y1, false, false); ui.Paint();
            ui.View.PointerUp(volumeX, slider.Y1, 0); ui.Paint();
            Check(ui.View.TimingFields.Single(f => f.Key == "volume").Value == "25", "Half-size volume dragging uses scaled coordinates across frames");
            ui.Key(13);
            Check(!ui.View.TimingSetupVisible && Math.Abs(ui.View.Document.TimingPoints[0].BeatLengthMs - 400) < .001,
                "Half-size timing fields and confirmation retain their input coordinates");
        }
    }

    private static void FloatingWindow()
    {
        var map = Map(); var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(1920, 1080);
        ui.Key(117);
        Check(!ui.Canvas.PaintCalls.Any(p => p.FillBounds is { X: 0, Y: 0, Width: 1920, Height: 1080 } && p.Opacity == .8f),
            "Timing setup leaves the editor undimmed");
        var start = ui.View.TimingSetupBounds;
        ui.View.PointerDown(start.X + 30, start.Y + 20, 0, false, false);
        Check(ui.View.WantsCapture, "Title drag captures the pointer");
        ui.View.PointerMove(1900, start.Y + 60, false, false); ui.Paint();
        ui.View.PointerUp(1900, start.Y + 60, 0); ui.Paint();
        var moved = ui.View.TimingSetupBounds;
        Check(moved.X > start.X && moved.Y == start.Y + 40 && moved.Right <= ui.Width && !ui.View.WantsCapture,
            "Title drag repositions and clamps the window, then releases capture");
        var fruit = ui.View.Document.Fruits.Single();
        var screen = ui.ScreenAt(fruit.TimeMs, fruit.X);
        Check(screen.X < moved.X, "The fixture exposes an object beside the floating window");
        ui.Click(screen.X, screen.Y);
        int playback = 0; ui.View.RequestTogglePlayback = () => playback++;
        ui.View.UpdateTransport(0, 10000, true, false, false, null, null); ui.Key(32);
        Check(playback == 1, "Playback shortcuts remain available outside the floating window");
        ui.Key(46);
        Check(ui.View.TimingSetupVisible && ui.View.Document.Fruits.Count == 0, "Outside selection and Delete reach the canvas");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.Fruits.Count == 1, "Outside undo restores the object independently of timing history");
        ui.Click(moved.X + 20, moved.Y + 18);
        Set(ui, "bpm", "150");
        ui.ClickFruit(fruit.Id); ui.Key(46);
        ui.Click(moved.X + 20, moved.Y + 18); ui.Key(13);
        Check(!ui.View.TimingSetupVisible && ui.View.Document.Fruits.Count == 0
            && Math.Abs(ui.View.Document.TimingPoints[0].BeatLengthMs - 400) < .001,
            $"Applying timing preserves outside edits: visible={ui.View.TimingSetupVisible}, fruits={ui.View.Document.Fruits.Count}, beat={ui.View.Document.TimingPoints[0].BeatLengthMs}, status={ui.View.StatusMessage}");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.Fruits.Count == 0 && ui.View.Document.TimingPoints[0].BeatLengthMs == 500,
            "Undoing timing preserves the independent object deletion");
        ui.Key(117); Set(ui, "bpm", "160");
        ui.View.Document.TimingPoints[0].BeatLengthMs = 300;
        ui.Key(13);
        Check(ui.View.TimingSetupVisible && ui.View.Document.TimingPoints[0].BeatLengthMs == 300
            && ui.Canvas.Texts.Any(t => t.Value == L.Get("timing.sourceChanged")), "A stale timing draft cannot overwrite newer timing");
        ui.Key(27); ui.Key(117); ui.Resize(980, 620);
        Check(ui.View.TimingSetupBounds.Right <= 980 && ui.View.TimingSetupBounds.Bottom <= 620,
            "Resizing retains reachable floating controls");
        ui.View.LoadDocument(map); ui.Paint();
        Check(!ui.View.TimingSetupVisible, "Document replacement closes its timing draft");
    }

    private static void MatchingDifficulties()
    {
        var source = Map();
        source.TimingOffsetMs = source.TimingPoints[0].TimeMs = 521;
        source.BeatLengthMs = source.TimingPoints[0].BeatLengthMs = 375;
        source.TimingPoints.Add(new() { TimeMs = 2021, BeatLengthMs = 500, SourceOrder = 3 });
        var target = source.DeepClone();
        target.Fruits[0].TimeMs = 896;
        target.Fruits.Add(new() { TimeMs = 2021, X = 160 });
        target.TimingPoints[0].Volume = 35;
        target.TimingPoints[0].SourceOrder = 2;
        target.TimingPoints.Add(new() { TimeMs = 750, Uninherited = false, BeatLengthMs = -100, Effects = 1, Volume = 40 });
        SongSetup.Set(target, "Editor", "Bookmarks", "521,2021");
        SongSetup.Set(target, "General", "PreviewTime", "900");
        var offset = target.DeepClone(); offset.TimingPoints[1].TimeMs++;
        var tempo = target.DeepClone(); tempo.TimingPoints[1].BeatLengthMs += .001;
        var meter = target.DeepClone(); meter.TimingPoints[1].Meter = 3;
        var missing = target.DeepClone(); missing.TimingPoints.RemoveAt(1);
        var project = BeatmapProject.FromDocuments([source, target, offset, tempo, meter, missing]);
        project.Difficulties[1].FaOnly = true;
        var ui = new Ui(false);
        ui.View.LoadProject(project); ui.Resize(980, 620); ui.Key(114);
        MapDocument[] Snapshot() => ui.View.CaptureProject().Difficulties.Select(d => d.Document).ToArray();
        bool Matches(MapDocument[] expected) => Snapshot().Zip(expected).All(p => p.First.ContentEquals(p.Second));
        var original = Snapshot();
        Set(ui, "page.offset", "541");
        Check(Snapshot()[1].ContentEquals(original[1]), "Timing is local by default");
        ui.Key('Z', ctrl: true);
        ui.ClickText(L.Get("timing.applyAll"));
        Check(!ui.View.IsDirty, "Sharing timing is a view option");
        Set(ui, "page.offset", "541");
        var unchanged = Snapshot()[1];
        Check(unchanged.TimingOffsetMs == 541 && unchanged.Fruits[0].TimeMs == 896
            && unchanged.TimingPoints.Single(p => !p.Uninherited).TimeMs == 750, "Move options are independent of sharing");
        ui.Key('Z', ctrl: true);
        ui.ClickText(L.Get("timing.moveNotes")); ui.ClickText(L.Get("timing.moveMarkers"));
        Set(ui, "page.offset", "541");
        var shifted = Snapshot();
        Check(shifted[0].Fruits[0].TimeMs == 1220 && shifted[1].Fruits[0].TimeMs == 916 && shifted[1].Fruits[1].TimeMs == 2021
            && shifted[1].TimingPoints[0].Volume == 35 && shifted[1].TimingPoints.Single(p => !p.Uninherited) is { TimeMs: 770, Effects: 1, Volume: 40 }
            && OsuTimeline.Bookmarks(shifted[1]).SequenceEqual(new[] { 541, 2021 }) && SongSetup.Get(shifted[1], "General", "PreviewTime") == "900",
            "Offset follows each matching difficulty's own section, notes, green lines and bookmarks");
        Check(shifted.Skip(2).Zip(original.Skip(2)).All(p => p.First.ContentEquals(p.Second))
            && ui.View.StatusMessage == L.Get("timing.appliedAll", 2, 6), "The whole red timing list must match before the edit");
        ui.Key('Z', ctrl: true); Check(Matches(original) && !ui.View.IsDirty, "Undo restores the matching set");
        ui.Key('Y', ctrl: true); Check(Matches(shifted), "Redo restores the matching set");
        Set(ui, "page.bpm", "120");
        var scaled = Snapshot();
        Check(scaled[1].Fruits[0].TimeMs == 1041 && scaled[1].TimingPoints.Single(p => !p.Uninherited).TimeMs == 770
            && OsuBeatmapWriter.Serialize(scaled[1]).ReadBack.TimingPoints.Any(p => p.Uninherited && p.TimeMs == 541 && p.BeatLengthMs == 500),
            "A subsequent BPM edit scales beats and exports without shifting greens");
        ui.View.SwitchDifficulty(1); ui.Paint(); ui.Key('Z', ctrl: true);
        Check(Matches(shifted), "A linked undo works from the FA-only target");
        ui.View.ChangeAudioPath("local.ogg");
        ui.View.SwitchDifficulty(0); ui.Paint(); ui.Key('Z', ctrl: true);
        Check(Snapshot()[1].AudioPath == "local.ogg" && ui.View.Document.ContentEquals(original[0]), "Undo preserves a later independent edit");

        target.CollaborationEditableRanges = [];
        ui.View.LoadProject(BeatmapProject.FromDocuments([source, target])); ui.Paint(); ui.Key(114);
        ui.ClickText(L.Get("timing.applyAll")); Set(ui, "page.offset", "541");
        Check(!ui.View.IsDirty && ui.View.StatusMessage == L.Get("collab.locked"), "A protected section blocks the entire edit");
        ui.Key(27);
    }

    private static void SharedSliderTiming()
    {
        var legacy = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,192,1000,2,0,L|240:192,1,140\n");
        var map = Map();
        var track = new CurveTrack { Kind = CurveKind.Linear };
        track.Nodes.AddRange([new() { TimeMs = 2000, X = 100 }, new() { TimeMs = 2500, X = 200 }]);
        map.Tracks.Add(track);
        var ui = new Ui(false);
        ui.View.LoadProject(BeatmapProject.FromDocuments([map, legacy])); ui.Paint(); ui.Key(114);
        ui.ClickText(L.Get("timing.applyAll")); ui.ClickText(L.Get("timing.moveNotes"));
        var offset = ui.View.TimingFields.Single(f => f.Key == "page.offset").Bounds;
        void Step() => ui.View.PointerDown(offset.Right + 8, offset.Y + 8, 0, true, false);
        Step();
        Check(ui.View.SliderConversionBusy && !ui.View.IsDirty, "Slider retiming waits for validation");
        ui.Key(27); ui.View.PointerUp(offset.Right + 8, offset.Y + 8, 0);
        Check(!ui.View.SliderConversionBusy && !ui.View.IsDirty, "Cancel discards every prepared difficulty");
        ui.Click(offset.X + 8, offset.Y + 8); ui.Key('A', ctrl: true); ui.Type("10");
        Step(); ui.View.PointerUp(offset.Right + 8, offset.Y + 8, 0);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (ui.View.SliderConversionBusy && timer.Elapsed.TotalSeconds < 10) { ui.Paint(); Thread.Sleep(1); }
        var results = ui.View.CaptureProject().Difficulties;
        Check(results[0].Document.Tracks.Single().Nodes[0].TimeMs == 2020
            && results[1].Document.ImportedSliders.Single().TimeMs == 1020,
            "Shift-step uses the typed offset and moves FSliders and Legacy sliders in their original representations");
        ui.Key('Z', ctrl: true);
        Check(ui.View.CaptureProject().Difficulties.All(d => d.Document.TimingOffsetMs == 10), "Undo restores the typed offset");
        ui.Key('Z', ctrl: true);
        Check(!ui.View.IsDirty, "Shared slider retiming undoes together");
    }

    private static void BatchAndMarkers()
    {
        var map = Map();
        map.TimingPoints.AddRange([
            new() { TimeMs = 2000, BeatLengthMs = 400, SourceOrder = 1 },
            new() { TimeMs = 0, BeatLengthMs = -100, Uninherited = false, Volume = 80, SourceOrder = 2 },
            new() { TimeMs = 500, BeatLengthMs = -50, Uninherited = false, Volume = 5, Effects = 1, SourceOrder = 3 },
            new() { TimeMs = 2000, BeatLengthMs = -100, Uninherited = false, Volume = 5, SourceOrder = 4 }]);
        SongSetup.Set(map, "Editor", "Bookmarks", "0,500,2000");
        SongSetup.Set(map, "General", "PreviewTime", "500");
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(980, 620);
        ui.View.UpdateTransport(500, 10000, true, false, false, null, null); ui.Key(114);
        ui.ClickText(L.Get("timing.moveMarkers")); Set(ui, "page.offset", "20");
        Check(ui.View.Document.TimingPoints.Where(p => !p.Uninherited).Select(p => p.TimeMs).SequenceEqual(new double[] { 20, 520, 2000 }),
            "Offset moves greens within original section boundaries");
        Check(OsuTimeline.Bookmarks(ui.View.Document).SequenceEqual(new[] { 20, 520, 2000 })
            && SongSetup.Get(ui.View.Document, "General", "PreviewTime") == "500" && ui.View.Document.Fruits[0].TimeMs == 1200,
            "Section bookmarks move independently of notes and preview");
        ui.Key('Z', ctrl: true); Check(ui.View.Document.ContentEquals(map), "Offset and markers undo together");
        Set(ui, "page.bpm", "150");
        Check(OsuTimeline.Bookmarks(ui.View.Document).SequenceEqual(new[] { 0, 500, 2000 })
            && ui.View.Document.TimingPoints.Where(p => !p.Uninherited).Select(p => p.TimeMs).SequenceEqual(new double[] { 0, 500, 2000 }),
            "Marker option does not scale with BPM");
        ui.Key('Z', ctrl: true); ui.Key(117); ui.ClickText(L.Get("timing.green")); ui.Key('A', ctrl: true);
        Check(ui.View.TimingFields.Single(f => f.Key == "offset").Value == "", "Mixed offsets remain blank");
        Set(ui, "shift", "-10"); ui.ClickText(L.Get("timing.shiftApply"));
        var offset = ui.View.TimingFields.Single(f => f.Key == "offset").Bounds;
        ui.Click(offset.Right + 12, offset.Y + 8);
        string copied = ""; ui.View.RequestCopyText = text => copied = text; ui.Key('C', ctrl: true);
        Check(TimingEditing.Parse(copied).Select(p => p.TimeMs).SequenceEqual(new double[] { -8, 492, 1992 }),
            "Signed shift and mixed-value arrows retain relative spacing");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true); ui.Key('C', ctrl: true);
        Check(TimingEditing.Parse(copied).Select(p => p.TimeMs).SequenceEqual(new double[] { 0, 500, 2000 }), "Draft undo restores batch shifts");
        ClickVolumeHeader(ui, ""); ui.Key('C', ctrl: true);
        Check(TimingEditing.Parse(copied).Select(p => p.TimeMs).SequenceEqual(new double[] { 500, 2000, 0 }), "Volume sorting preserves selected IDs and chronological ties");
        ClickVolumeHeader(ui, " ↑"); ui.Key('C', ctrl: true);
        Check(TimingEditing.Parse(copied).Select(p => p.TimeMs).SequenceEqual(new double[] { 0, 500, 2000 }), "Descending sorting preserves chronological ties");
        ClickVolumeHeader(ui, " ↓"); ui.Key(36); ui.Key(40, shift: true); ui.Key('C', ctrl: true);
        Check(TimingEditing.Parse(copied).Select(p => p.TimeMs).SequenceEqual(new double[] { 500, 2000 }), "Range selection follows volume display order");
        ui.Key(46); ui.Key(13);
        Check(ui.View.Document.TimingPoints.Count == 3 && ui.View.Document.TimingPoints.Count(p => !p.Uninherited) == 1
            && ui.View.Document.TimingPoints.Single(p => !p.Uninherited).Volume == 80, "Sorted range deletion removes only selected 5 percent lines");
        ui.Key('Z', ctrl: true); Check(ui.View.Document.ContentEquals(map), "Sorted deletion restores source order on undo");
        ui.Key(117); ui.ClickText(L.Get("timing.green")); ui.Key('A', ctrl: true);
        Set(ui, "shift", "2147483647"); ui.ClickText(L.Get("timing.shiftApply")); ui.Key('C', ctrl: true);
        Check(TimingEditing.Parse(copied).Select(p => p.TimeMs).SequenceEqual(new double[] { 0, 500, 2000 }), "An overflowing batch shift rejects every row atomically");
        Set(ui, "shift", "25"); ui.ClickText(L.Get("timing.shiftApply")); ui.Key(13);
        Check(ui.View.Document.TimingPoints.Where(p => !p.Uninherited).Select(p => p.TimeMs).SequenceEqual(new double[] { 25, 525, 2025 }), "F6 confirms the whole batch");
        ui.Key('Z', ctrl: true); Check(ui.View.Document.ContentEquals(map), "One content undo restores batch apply");
    }

    private static void ClickVolumeHeader(Ui ui, string arrow)
    {
        var label = ui.Canvas.Texts.Single(t => t.Value == L.Get("timing.volumeShort") + arrow
            && Math.Abs(t.Y - ui.View.TimingSetupBounds.Y - 106) < .01);
        ui.Click(label.X + 2, label.Y + 2);
    }

    private static void Scrollbar(bool halfSize = false)
    {
        var map = Map();
        for (int i = 1; i < 200; i++) map.TimingPoints.Add(new TimingPoint { TimeMs = i * 1000, BeatLengthMs = -100, Uninherited = false, Volume = i % 2 == 0 ? 100 : 80 });
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(980, 620); ui.Key(117);
        if (halfSize)
        {
            var r = ui.View.TimingSetupBounds;
            ui.View.PointerDown(r.Right - 2, r.Bottom - 2, 0, false, false);
            ui.View.PointerMove(r.X, r.Y, false, false); ui.Paint();
            ui.View.PointerUp(r.X, r.Y, 0); ui.Paint();
        }
        var (track, thumb, maximum) = ui.View.TimingScrollbar;
        Check(maximum > 0, "Dense timing list has a scrollbar");
        float x = thumb.X + thumb.Width / 2, y = thumb.Y + thumb.Height / 2;
        ui.View.PointerDown(x, y, 0, false, false);
        Check(ui.View.WantsCapture, "Scrollbar captures pointer for dragging outside the window");
        ui.View.PointerMove(x, y, false, false); ui.Paint();
        Check(ui.View.TimingScrollbar.Thumb == thumb, "Grabbing thumb does not jump the list");
        ui.View.PointerMove(x + 50, track.Bottom + 50, false, false); ui.Paint();
        Check(Math.Abs(ui.View.TimingScrollbar.Thumb.Bottom - track.Bottom) < .01, "Dragging outside track reaches the last row");
        ui.View.PointerUp(x, track.Bottom + 50, 0);
        Check(!ui.View.WantsCapture, "Releasing scrollbar releases pointer capture");
        ui.View.PointerMove(x, track.Y, false, false); ui.Paint();
        Check(Math.Abs(ui.View.TimingScrollbar.Thumb.Bottom - track.Bottom) < .01, "Released scrollbar no longer follows pointer");
        ui.View.PointerDown(x, track.Y, 0, false, false); ui.Paint();
        Check(ui.View.TimingScrollbar.Thumb.Y == track.Y, "Track click reaches the first row");
        ui.View.CancelInteraction();
        ui.View.PointerMove(x, track.Bottom, false, false); ui.Paint();
        Check(ui.View.TimingScrollbar.Thumb.Y == track.Y, "Capture cancellation ends scrollbar drag");
        Check(ui.View.TimingFields.Single(f => f.Key == "offset").Value == "0", "Scrolling preserves row selection");
        ui.Key(13);
        Check(ui.View.Document.ContentEquals(map) && !ui.View.IsDirty, "Scrolling leaves timing draft and document unchanged");
    }

    public static void Metronome()
    {
        var ui = new Ui(false); ui.LoadDocument(Map());
        var events = new List<(Hitsound Sound, double Time)>();
        ui.View.RequestScheduleHitsound = (s, t) => events.Add((s, t));
        ui.View.RequestStopHitsounds = () => { };
        ui.View.UpdateTransport(0, 10000, true, false, false, null, null);
        ui.Key(114);
        void At(double time, bool playing = true) => ui.View.UpdateTransport(time, 10000, true, playing, false, null, null);
        for (int time = 0; time <= 400; time += 50) At(time);
        Check(events.Select(e => e.Time).SequenceEqual(new double[] { 0, 500 }), "Normal metronome schedules whole beats once");
        Check(events[0].Sound.Name == "metronome-downbeat" && events[1].Sound.Name == "metronome-tick", "Measure starts use distinct accent sample");
        events.Clear(); ui.Key(17, ctrl: true);
        for (int time = 501; time <= 1001; time += 50) At(time);
        Check(events.Select(e => e.Time).SequenceEqual(new double[] { 750, 1000 }), "Ctrl with even snap schedules two ticks per beat");
        events.Clear(); ui.View.KeyUp(17);
        for (int time = 1100; time <= 1400; time += 50) At(time);
        Check(events.Select(e => e.Time).SequenceEqual(new double[] { 1500 }), "Releasing Ctrl restores whole beats");
        events.Clear(); At(1400, false); At(1400, false); Check(events.Count == 0, "Paused updates are silent");
        At(0); Check(events.Count == 1 && events[0].Time == 0, "Backward seek restarts schedule at new position");
        ui.Key(112); events.Clear(); At(10); Check(events.All(e => !e.Sound.Name.StartsWith("metronome")), "Compose has no timing metronome");
        foreach (int snap in new[] { 3, 6, 9, 12, 5, 7, 16 })
        {
            ui.Key(114); ui.SetSnapDivisor(snap); events.Clear(); ui.Key(17, ctrl: true);
            At(0, false);
            for (int time = 1; time <= 451; time += 50) At(time);
            int expected = snap % 3 == 0 ? 3 : snap % 2 == 0 ? 2 : 1;
            Check(events.Count == expected, "Ctrl respects triplet/even/odd Snap family: " + snap);
            ui.Key(112);
        }
    }

    public static void Waveform()
    {
        var ui = new Ui(false); var map = Map(); map.AudioPath = "synthetic.wav";
        int loads = 0;
        var pending = new TaskCompletionSource<AudioWaveform>();
        ui.View.RequestWaveform = (_, _) => { loads++; return pending.Task; };
        ui.LoadDocument(map); ui.Resize(980, 620);
        ui.View.UpdateTransport(0, 10000, true, false, false, null, map.AudioPath);
        ui.View.UpdateTransport(1000, 10000, true, false, false, null, map.AudioPath); ui.Key(114);
        Check(!ui.View.WaveformNeedsRedraw, "Pending waveform does not busy-loop rendering");
        pending.SetResult(new AudioWaveform(Enumerable.Range(0, 10000).Select(i => .3f + .7f * (float)Math.Abs(Math.Sin(i * .017))).ToArray(), 1));
        Check(ui.View.WaveformNeedsRedraw, "Decoded waveform wakes a paused editor"); ui.Paint();
        Check(!ui.View.WaveformNeedsRedraw, "Completed waveform is consumed once");
        var before = ui.View.Document.DeepClone();
        var r = ui.View.WaveformBounds;
        var envelope = ui.Canvas.WaveformTiles[0];
        Check(envelope.Length > 20 && envelope.All(p => p.Y >= ui.View.WaveformGridTop - .001 && p.Y <= ui.View.WaveformRulerY + .001),
            "The waveform contour stays inside the grid.");
        for (int i = 0; i < envelope.Length / 2; i++)
            Check(envelope[i].X == envelope[^(i + 1)].X && envelope[i].Y < envelope[^(i + 1)].Y
                && (i == 0 || envelope[i].X > envelope[i - 1].X), "The two waveform edges must form a continuous contour.");
        Check(ui.Canvas.Texts.All(t => !t.Value.Contains("Alt + wheel")), "Waveform omits instructional caption");
        var quarterTicks = ui.Canvas.Lines.Where(l => l.Y2 == ui.View.WaveformRulerY && l.Y1 < l.Y2).ToArray();
        Check(quarterTicks.Any(l => l.Color == 0x66AAFF), "Waveform ruler includes quarter snap ticks");
        Check(quarterTicks.Any(l => l.Color == 0x66AAFF && l.Y1 == ui.View.WaveformGridTop && l.Opacity == .55f),
            "Snap subdivisions extend across the waveform grid");
        Check(Math.Abs((ui.View.WaveformGridTop + ui.View.WaveformRulerY) / 2 - (r.Y + r.Height / 2)) < .001,
            "Waveform grid is symmetric around the audio center");
        Check(!ui.Canvas.Lines.Any(l => l.X1 == r.X && l.X2 == r.Right && l.Y1 == l.Y2
            && l.Y1 > ui.View.WaveformGridTop && l.Y1 < ui.View.WaveformRulerY),
            "Waveform band has no internal horizontal reference lines");
        ui.View.UpdateTransport(1001, 10000, true, true, false, null, map.AudioPath); ui.Paint();
        var moved = ui.Canvas.WaveformTiles[0];
        Check(envelope.Take(20).Select(p => p.Y).SequenceEqual(moved.Take(20).Select(p => p.Y))
            && moved[10].X < envelope[10].X, "Playback translates fixed envelope peaks without resampling flicker");
        ui.SetSnapDivisor(3);
        var tripletTicks = ui.Canvas.Lines.Where(l => l.Y2 == ui.View.WaveformRulerY && l.Y1 < l.Y2).ToArray();
        Check(tripletTicks.Length < quarterTicks.Length && tripletTicks.Any(l => l.Color == 0xBB66EE), "Changing Snap updates ruler subdivisions and colours");
        float RedX() => ui.Canvas.Texts.Single(t => t.Value == "120 BPM").X;
        float red = RedX();
        ui.View.Wheel(r.X + r.Width / 2, r.Y + 80, 120, false, false, true); ui.Paint();
        Check(RedX() < red && loads == 1, $"Zoom spreads red lines without decoding audio again: {red} -> {RedX()}, loads {loads}, playhead {ui.View.PlayheadMs}");
        ui.Click(RedX() - 5, r.Y + 80);
        Check(ui.View.TimingSetupVisible && ui.View.TimingFields.Any(f => f.Key == "bpm"), "Clicking a red line opens its BPM properties");
        ui.Key(27); ui.Key(112);
        Check(ui.View.Document.ContentEquals(before), "Waveform navigation and cancelled timing edit preserve content");
        var dense = Map();
        foreach (int time in new[] { 10, 20, 30, 1000, 2000 })
            dense.TimingPoints.Add(new TimingPoint { TimeMs = time, BeatLengthMs = 400, Uninherited = true });
        ui.LoadDocument(dense); ui.Key(114);
        r = ui.View.WaveformBounds;
        var labels = ui.Canvas.Texts.Where(t => t.Value.EndsWith(" BPM") && t.Y >= ui.View.WaveformGridTop - 78 && t.Y <= ui.View.WaveformGridTop - 24).ToArray();
        Check(labels.Length == dense.TimingPoints.Count, "Every dense red point keeps its BPM label");
        Check(labels.Select(t => t.Y).Distinct().Count() == 4, "Nearby BPM labels use separate rows");
        Check(labels.All(t => t.X >= r.X && t.X + t.Value.Length * 12 * .6f <= r.Right),
            "BPM labels stay within the waveform width");
        Check(ui.Canvas.Lines.Count(l => l.Y1 >= ui.View.WaveformGridTop - 56 && l.Y1 <= ui.View.WaveformGridTop - 2 && l.Y2 == ui.View.WaveformRulerY) == dense.TimingPoints.Count,
            "Staggered labels preserve every red timing line");
        dense.TimingPoints.Add(new TimingPoint { TimeMs = 40, BeatLengthMs = 450, Uninherited = true });
        ui.LoadDocument(dense); ui.Key(114);
        Check(ui.Canvas.Texts.Count(t => t.Value.EndsWith(" BPM")) == dense.TimingPoints.Count,
            "Even when all label rows are occupied no BPM label is dropped");
    }

    private static MapDocument Map() => OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n128,192,1200,1,0,0:0:0:0:\n");
    private static void ClickProperty(Ui ui, string text)
    {
        var bounds = ui.View.TimingSetupBounds;
        var label = ui.Canvas.Texts.Single(t => t.Value == text && t.X > bounds.X && t.X < bounds.X + 380 && t.Y > bounds.Y + 98);
        ui.Click(label.X + 2, label.Y + 2);
    }

    private static void Set(Ui ui, string key, string value)
    {
        var bounds = ui.View.TimingFields.Single(f => f.Key == key).Bounds;
        ui.Click(bounds.X + 8, bounds.Y + 8); ui.Key('A', ctrl: true); ui.Type(value); ui.Key(13);
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
