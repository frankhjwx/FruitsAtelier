using FruitsAtelier.App.Editor;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class TimingPresentationTests
{
    public static void Run()
    {
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (var size in new[] { (980, 620), (1440, 900) })
            {
                L.SetLanguage(locale);
                MappingFlagEdges(size.Item1, size.Item2);
                var map = new MapDocument { DurationMs = 20000 };
                map.TimingPoints.AddRange([
                    new() { TimeMs = 0, BeatLengthMs = 500, SampleSet = 1, Volume = 60 },
                    new() { TimeMs = 1000, BeatLengthMs = -100, Uninherited = false, SampleSet = 2, SampleIndex = 50, Volume = 80, Effects = 1 },
                    new() { TimeMs = 2000, BeatLengthMs = 400, SampleSet = 3, SampleIndex = 2, Volume = 40 }]);
                var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(size.Item1, size.Item2);
                ui.View.UpdateTransport(1200, 20000, true, false, false, null, null); ui.Paint();
                var original = ui.View.Document.DeepClone(); var conversion = ui.View.Conversion;
                var timeline = ui.View.ObjectTimelineBounds;
                var flags = ui.Canvas.Texts.Where(t => t.Value == L.Get("timeline.bpmValue", 120d) || t.Value == L.Get("timeline.bpmValue", 150d))
                    .Where(t => t.Y >= timeline.Y && t.Y < timeline.Bottom).ToArray();
                Check(flags.Length > 0, "Mapping must show a BPM flag at visible red lines");
                Check(flags.All(t => Math.Abs(t.X - 5 - timeline.X - ((t.Value == L.Get("timeline.bpmValue", 120d) ? 0 : 2000) - ui.View.ObjectTimelineStartMs) * ui.View.ObjectTimelinePixelsPerMs) < .01),
                    "Mapping flags must remain anchored to red-line times");
                ui.View.ShowHitsoundingPage(); ui.Paint();
                var headings = new[] { "timing.bpm", "hitsounding.timingSet", "volume.title", "timeline.kiaiIndicator" }
                    .Select(key => ui.Canvas.Texts.Single(t => t.Value == L.Get(key) && Math.Abs(t.X - ui.View.SamplesetBounds.X - 2) < .01)).ToArray();
                Check(headings.Zip(headings.Skip(1)).All(pair => pair.Second.Y > pair.First.Y + 15), "Timing tracks must have distinct ordered rows");
                Check(ui.View.SamplesetBounds.Bottom < headings[0].Y && ui.View.AdditionsBounds.Bottom < headings[0].Y,
                    "Bank selectors must not overlap timing track headings");
                var bpm = ui.Canvas.Texts.Single(t => t.Value == "120" && t.Y == headings[0].Y);
                float x = bpm.X + 4, y = bpm.Y + 4;
                ui.View.PointerDown(x, y, 0, false, false);
                ui.View.PointerMove(x + 100, y, false, false); ui.View.PointerUp(x + 100, y, 0); ui.Paint();
                Check(original.ContentEquals(ui.View.Document) && !ui.View.IsDirty, "BPM track dragging must not move red lines");
                Check(ReferenceEquals(conversion, ui.View.Conversion), "Timing presentation and selection must reuse conversion");
                ui.View.UpdateTransport(3500, 20000, true, false, false, null, null); ui.Paint();
                Check(ui.Canvas.Texts.Any(t => t.Value == "150" && t.Y == headings[0].Y), "BPM track must retain the preceding red value when its start is offscreen");
                L.SetLanguage(locale == "en" ? "zh-CN" : "en"); ui.Paint();
                Check(original.ContentEquals(ui.View.Document), "Language and viewport changes must preserve content");
                foreach (bool playing in new[] { false, true })
                {
                    ui.View.UpdateTransport(1200, 20000, true, playing, false, null, null); ui.Paint();
                    var seekConversion = ui.View.Conversion;
                    float zero = ui.View.HitsoundingTimingHandleBounds(ui.View.Document.TimingPoints[0]).X + 4;
                    float twoSeconds = ui.View.HitsoundingTimingHandleBounds(ui.View.Document.TimingPoints[2]).X + 4;
                    double requested = -1;
                    ui.View.RequestSeek = time => requested = time;
                    ui.Click(zero + (twoSeconds - zero) * .867f, headings[0].Y - 20);
                    Check(Math.Abs(ui.View.PlayheadMs - 1734) < .01 && Math.Abs(requested - 1734) < .01,
                        "Ruler clicks must seek to the exact pointer time without beat snapping");
                    Check(ui.View.AudioPlaying == playing && original.ContentEquals(ui.View.Document) && !ui.View.IsDirty
                        && ReferenceEquals(seekConversion, ui.View.Conversion), "Ruler seeking must preserve playback state, content and conversion");
                }
                InlineTiming(size.Item1, size.Item2);
            }
        }
        finally { L.SetLanguage(language); }
        MergedTracks();
        LiveTimingSamples();
    }

    private static void LiveTimingSamples()
    {
        var map = new MapDocument { DurationMs = 10000 };
        map.TimingPoints.AddRange([
            new() { TimeMs = 0, SampleSet = 1 },
            new() { TimeMs = 1000, Uninherited = false, BeatLengthMs = -100, SampleSet = 2, Volume = 60 },
            new() { TimeMs = 2000, SampleSet = 1 }]);
        map.Fruits.Add(new() { TimeMs = 1250, X = 256 });
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(1440, 900);
        var view = ui.View; view.ShowHitsoundingPage();
        view.UpdateTransport(1000, 10000, true, true, false, null, null); ui.Paint();
        var before = view.Document.DeepClone();
        var handle = view.HitsoundingTimingHandleBounds(view.Document.TimingPoints[1]);
        float x = handle.X + 25, y = handle.Y - 66;
        ui.Click(x, y); ui.Click(x, y);
        ui.Type("D:"); ui.Key('5'); ui.Type("5"); ui.Paint();
        Check(view.Document.TimingPoints.Count == 3 && view.Document.TimingPoints[1] is { SampleSet: 3, SampleIndex: 5 },
            "A typed 5 belongs to the active field even at an existing timing point");
        var block = HitsoundingPanelTests.LaneBlocks(ui, 1).Single();
        Check(ui.Canvas.Outlines.Any(o => o.Bounds == block && o.Color == 0xDC747B)
            && ui.Canvas.Texts.Any(t => t.Value == "5" && block.Contains(t.X, t.Y)),
            "The inherited sound tag reflects the bank and index while typing");
        var heard = new List<Hitsound>(); view.RequestHitsound = heard.Add;
        view.UpdateTransport(1250, 10000, true, true, false, null, null);
        Check(view.IsEditingText && heard.Single().SampleSet == 3, "Playback uses the new bank while the field is open");
        ui.Key('Z', ctrl: true);
        Check(!view.IsEditingText && before.ContentEquals(view.Document), "Undo while typing restores the entire edit");
        ui.Key('Y', ctrl: true);
        Check(view.Document.TimingPoints[1] is { SampleSet: 3, SampleIndex: 5 }, "Redo restores the entire value");
        ui.Click(x, y); ui.Click(x, y + 24); ui.Type("75");
        MapDocument? saved = null;
        view.RequestSave = () => { if (view.PrepareFileOperation()) saved = view.Document.DeepClone(); };
        ui.Key('S', ctrl: true);
        Check(saved?.TimingPoints[1].Volume == 75 && !view.IsEditingText, "Save includes a live volume edit without Enter");

        view.Document.CollaborationEditableRanges = [];
        ui.Click(x, y); ui.Type("S:8"); ui.Key(13);
        Check(view.Document.TimingPoints[1] is { SampleSet: 3, SampleIndex: 5 }
            && view.HitsoundingTimingHandleBounds(view.Document.TimingPoints[1]).Width > 0,
            "A rejected change restores the timing point and its handle");
    }

    private static void InlineTiming(int width, int height)
    {
        var map = new MapDocument { DurationMs = 10000 };
        map.TimingPoints.AddRange([
            new() { TimeMs = 0, SampleSet = 2, SampleIndex = 2, Volume = 45 },
            new() { TimeMs = 1000, SampleSet = 1, Volume = 80, SourceOrder = 1 },
            new() { TimeMs = 1000, Uninherited = false, BeatLengthMs = -50, SampleSet = 2, SampleIndex = 2, Volume = 45, Effects = 8, SourceOrder = 2 },
            new() { TimeMs = 2000, Volume = 45 }]);
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(width, height); ui.View.ShowHitsoundingPage();
        var view = ui.View;
        view.UpdateTransport(1200, 10000, true, false, false, null, null); ui.Paint();
        var expected = view.Document.DeepClone(); var conversion = view.Conversion;
        var handle = view.HitsoundingTimingHandleBounds(view.Document.TimingPoints[2]);
        float x = (handle.X + view.HitsoundingTimingHandleBounds(view.Document.TimingPoints[3]).X) / 2 + 4;
        float set = handle.Y - 66, volume = set + 24, kiai = set + 48;
        ui.Click(x, set);
        Check(!view.IsEditingText && !view.IsDirty, "The first click selects one timing interval");
        CheckSwitch(0x54728C);
        view.PointerDoubleClick(x, set, false, false); view.PointerUp(x, set, 0); ui.Paint();
        Check(view.IsEditingText && ui.Canvas.Texts.Any(t => t.Value == "S:2" && t.X > handle.X && Math.Abs(t.Y - set) < 12),
            "A double-click opens the selected point inside a merged sample run");
        ui.Key('D'); ui.Type("d:"); ui.Paint();
        Check(expected.ContentEquals(view.Document) && ReferenceEquals(conversion, view.Conversion), "A partial bank leaves timing untouched");
        ui.Type("68"); ui.Paint();
        expected.TimingPoints[2].SampleSet = 3; expected.TimingPoints[2].SampleIndex = 68;
        Check(view.IsEditingText && view.IsDirty && expected.ContentEquals(view.Document) && ReferenceEquals(conversion, view.Conversion),
            "Typing updates only the selected green point immediately and reuses geometry");
        ui.Key(13);
        Check(!view.IsEditingText && expected.ContentEquals(view.Document), "Enter ends the edit without changing the value again");
        conversion = view.Conversion;
        foreach (string invalid in new[] { "S", "S:", "X:3", "N:-1", "S:2:3", "D:10001", "4", "101", "5.5", "63%", "7x0" })
        {
            ui.Click(x, char.IsAsciiDigit(invalid[0]) ? volume : set);
            Check(view.IsEditingText, "The selected interval remains editable");
            view.PasteFieldText(invalid); ui.Key(13);
            Check(!view.IsEditingText && expected.ContentEquals(view.Document) && ReferenceEquals(conversion, view.Conversion),
                $"Invalid timing input '{invalid}' must be discarded in full");
        }
        ui.Click(x, volume); ui.Type("90"); ui.Key(27);
        Check(expected.ContentEquals(view.Document), "Escape restores the original value");
        ui.Click(x, set); ui.Type("N:1"); ui.Click(x, volume);
        expected.TimingPoints[2].SampleSet = 1; expected.TimingPoints[2].SampleIndex = 1;
        Check(view.IsEditingText && expected.ContentEquals(view.Document), "Switching rows keeps a valid edit");
        view.PasteFieldText("5");
        expected.TimingPoints[2].Volume = 5;
        Check(expected.ContentEquals(view.Document), "Pasting minimum volume applies to one point immediately");
        ui.Key(13);
        ui.Click(x, volume); ui.Type("101"); ui.Paint();
        Check(expected.ContentEquals(view.Document), "An out-of-range volume cannot leave a valid prefix applied");
        ui.Key(8);
        Check(view.Document.TimingPoints[2].Volume == 10, "Backspace applies a corrected volume");
        ui.Type("0"); ui.Paint();
        expected.TimingPoints[2].Volume = 100;
        Check(expected.ContentEquals(view.Document), "Maximum volume is inclusive");
        ui.Click(x, kiai); expected.TimingPoints[2].Effects = 9;
        Check(!view.IsEditingText && expected.ContentEquals(view.Document), "The Kiai switch preserves unrelated effects");
        CheckSwitch(0xD89532);
        ui.Key('Z', ctrl: true); expected.TimingPoints[2].Effects = 8;
        Check(expected.ContentEquals(view.Document), "Kiai is one undo step");
        ui.Key('Y', ctrl: true); expected.TimingPoints[2].Effects = 9;
        Check(expected.ContentEquals(view.Document), "Redo restores the timing edit");
        for (int i = 0; i < 5; i++) ui.Key('Z', ctrl: true);
        Check(!view.IsDirty && map.ContentEquals(view.Document), "Only successful timing changes enter history");

        float red = view.HitsoundingTimingHandleBounds(view.Document.TimingPoints[3]).X + 16;
        ui.Click(red, kiai); ui.Click(red, set); ui.Key(13);
        Check(!view.IsDirty && view.Document.TimingPoints[3].SampleSet == 0, "Confirming an unchanged inherited bank preserves inheritance");
        ui.Click(red, set); ui.Type("N:10000"); ui.Key(13);
        Check(view.Document.TimingPoints[3] is { SampleSet: 1, SampleIndex: 10000 }, "Normal accepts the maximum custom index");
        ui.Click(red, set); ui.Key(46); ui.Key(13);
        Check(view.Document.TimingPoints[3].SampleIndex == 10000, "Deleting selected text and confirming an empty field keeps the current value");
        ui.Click(red, set); ui.Type("S:0"); ui.Key(13);
        Check(view.Document.TimingPoints[3] is { SampleSet: 2, SampleIndex: 0 }, "Soft accepts the default index");

        void CheckSwitch(uint colour)
        {
            var toggle = ui.Canvas.Fills.Single(f => f.Color == colour && f.Bounds.Height == 14 && Math.Abs(f.Bounds.Y - kiai) < 10).Bounds;
            float offset = toggle.X - (handle.X + 4);
            Check(offset is >= 0 and <= 4, "The Kiai switch aligns with the selected point even in a merged run");
            var canvas = (FruitsAtelier.App.Rendering.ICanvas)ui.Canvas;
            Check(!ui.Canvas.Texts.Any(t => Math.Abs(t.Y - kiai) < 10 && t.X < toggle.Right && t.X + canvas.MeasureText(t.Value, t.Size, t.Bold) > toggle.X),
                "The Kiai label must leave room for the switch");
        }
    }

    private static void MappingFlagEdges(int width, int height)
    {
        var map = new MapDocument { DurationMs = 30000 };
        map.TimingPoints.Add(new() { TimeMs = 10000, BeatLengthMs = 500 });
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(width, height); ui.Paint();
        var original = ui.View.Document.DeepClone();
        var conversion = ui.View.Conversion;
        var timeline = ui.View.ObjectTimelineBounds;
        double scale = ui.View.ObjectTimelinePixelsPerMs;
        string label = L.Get("timeline.bpmValue", 120d);
        float labelWidth = ((FruitsAtelier.App.Rendering.ICanvas)ui.Canvas).MeasureText(label, 10, true) + 10;
        foreach (float offset in new[] { -labelWidth - 1, -labelWidth + 1, -1, 0, 1,
                     timeline.Width - labelWidth - 1, timeline.Width - labelWidth + 1, timeline.Width - 1 })
        {
            ui.View.UpdateTransport(10000 + (timeline.Width / 2 - offset) / scale, 30000, true, false, false, null, null);
            ui.Paint();
            var flags = ui.Canvas.Texts.Where(t => t.Value == label && t.Y >= timeline.Y && t.Y < timeline.Bottom).ToArray();
            Check(flags.Length == (offset + labelWidth > 0 ? 1 : 0),
                "BPM flags must draw while partially visible at either viewport edge");
            if (flags.Length > 0)
                Check(Math.Abs(flags[0].X - timeline.X - offset - 5) < .01,
                    "Clipped BPM flags must keep their red-line anchor without jumping");
        }
        Check(original.ContentEquals(ui.View.Document) && ReferenceEquals(conversion, ui.View.Conversion),
            "BPM edge scrolling must preserve content and reuse conversion");
    }

    private static void MergedTracks()
    {
        var map = new MapDocument { DurationMs = 10000 };
        map.TimingPoints.AddRange([
            new() { TimeMs = 0, BeatLengthMs = 500, SampleSet = 2, Volume = 80 },
            new() { TimeMs = 1000, BeatLengthMs = -100, Uninherited = false, SampleSet = 3, SampleIndex = 1, Volume = 80 },
            new() { TimeMs = 1500, BeatLengthMs = -100, Uninherited = false, SampleSet = 2, Volume = 80 },
            new() { TimeMs = 2000, BeatLengthMs = 500, SampleSet = 2, Volume = 80 },
            new() { TimeMs = 3000, BeatLengthMs = -100, Uninherited = false, SampleSet = 2, Volume = 80, Effects = 1 }]);
        var ui = new Ui(false); ui.LoadDocument(map); ui.Resize(1440, 900);
        ui.View.ShowHitsoundingPage(); ui.View.UpdateTransport(1200, 10000, true, false, false, null, null); ui.Paint();
        var original = ui.View.Document.DeepClone(); var conversion = ui.View.Conversion;
        Check(Cells(0xE77785).Length == 1, "Equal BPM red points must merge visually");
        var green = Cells(0x72C686);
        Check(green.GroupBy(b => b.Y).OrderBy(g => g.Key).Select(g => g.Count()).SequenceEqual(new[] { 3, 1 }),
            "Sample bank changes must not split the unchanged volume track");
        Check(Cells(0x54728C).Length == 1 && Cells(0xD89532).Length == 1, "Kiai must merge Off and show On in its separate orange interval");
        Check(!ui.Canvas.Lines.Any(l => l.Color == 0xD89532), "Kiai state uses its track without a second indicator line");
        Check(map.TimingPoints.All(p => ui.View.HitsoundingTimingHandleBounds(ui.View.Document.TimingPoints.Single(t => t.TimeMs == p.TimeMs)).Height > 0),
            "Merged tracks must retain every original timing handle");
        ui.View.PointerMove(ui.View.SamplesetBounds.Right + 50, 260, false, false); ui.Paint();
        Check(original.ContentEquals(ui.View.Document) && ReferenceEquals(conversion, ui.View.Conversion), "Merged display and hover must preserve timing data and conversion");
        FruitsAtelier.App.Rendering.Rect[] Cells(uint colour) => ui.Canvas.Fills.Where(f => f.Color == colour && f.Bounds.Height == 22).Select(f => f.Bounds).ToArray();
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
