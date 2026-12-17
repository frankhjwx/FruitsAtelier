using FruitsAtelier.Core;

internal static class TimelineOverviewTests
{
    public static void KiaiPulse()
    {
        var map = new MapDocument { DurationMs = 3000, IsDemo = false };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Effects = 0 });
        map.TimingPoints.Add(new() { TimeMs = 1000, BeatLengthMs = 500, Effects = 1 });
        map.TimingPoints.Add(new() { TimeMs = 1250, BeatLengthMs = -100, Uninherited = false, Effects = 1 });
        map.TimingPoints.Add(new() { TimeMs = 2000, BeatLengthMs = 500, Effects = 0 });
        map.Fruits.Add(new() { TimeMs = 2500, X = 256 });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        float? PulseAt(double time)
        {
            ui.View.UpdateTransport(time, 3000, true, false, false, null, null); ui.Paint();
            var plot = ui.View.CanvasPlotBounds;
            return ui.Canvas.PaintCalls.Where(call => call.Color == 0xD89532 && call.FillBounds is { } bounds
                    && bounds.X == plot.X + 10 && bounds.Y == plot.Y + 10 && bounds.Width == 88)
                .Select(call => (float?)call.Opacity).SingleOrDefault();
        }
        Check(PulseAt(999) is null, "Kiai indicator appeared before the interval");
        float first = PulseAt(1000) ?? throw new Exception("Kiai indicator missing at interval start");
        float faded = PulseAt(1250) ?? throw new Exception("Kiai indicator disappeared between beats");
        float next = PulseAt(1500) ?? throw new Exception("Kiai indicator missing at the next full beat");
        Check(first > faded && next > faded && Math.Abs(first - next) < .001f,
            "Kiai indicator must pulse each full beat and fade between beats");
        Check(PulseAt(2000) is null, "Kiai indicator remained after the interval");
        ui.View.Document.TimingPoints.Single(p => p.TimeMs == 2000).Effects = 1;
        Check(PulseAt(2000) is not null, "Changing Kiai timing did not refresh the indicator");
    }

    public static void StoryboardBreakRendering()
    {
        var map = new MapDocument { DurationMs = 5000, IsDemo = false };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500 });
        map.Fruits.Add(new() { TimeMs = 1000, X = 256 });
        var events = new OsuSection { Name = "Events" };
        events.Lines.AddRange(Enumerable.Range(0, 25000).Select(i => $"Sprite,Foreground,Centre,bg{i}.png,320,240"));
        map.OriginalSections.Add(events);
        OsuTimeline.AddBreak(map, 1500, 3000);
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(2000, 5000, false, false, false, null, null);
        ui.Paint();
        long before = GC.GetAllocatedBytesForCurrentThread();
        ui.Paint();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Check(allocated < 1_000_000, $"Repainting a storyboard-heavy map allocated {allocated} bytes");
    }

    public static void ComboColours()
    {
        var map = new MapDocument { DurationMs = 3000, IsDemo = false };
        map.Fruits.Add(new() { TimeMs = 1000, X = 100, OriginalLine = "100,192,1000,1,0,0:0:0:0:" });
        map.Fruits.Add(new() { TimeMs = 1500, X = 200, OriginalLine = "200,192,1500,1,0,0:0:0:0:" });
        map.Fruits.Add(new() { TimeMs = 2000, X = 300, OriginalLine = "300,192,2000,5,0,0:0:0:0:" });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(1500, 3000, true, false, false, null, null); ui.Paint();
        var timeline = ui.View.ObjectTimelineBounds;
        float X(double time) => timeline.X + (float)((time - ui.View.ObjectTimelineStartMs) * ui.View.ObjectTimelinePixelsPerMs);
        uint Color(double time) => ui.Canvas.Circles.Single(f => f.Filled && f.Radius == 19 && f.Y == timeline.Y + 27
            && Math.Abs(f.X - X(time)) < .01f).Color;
        uint firstColor = Color(1000);
        Check(Color(1000) == Color(1500) && Color(1500) != Color(2000),
            "Object timeline must use one combo colour until New Combo");
        Check(ui.Canvas.Circles.Count(c => c.Radius == 19 && c.Color == 0xFFFFFF
            && c.Y == timeline.Y + 27) == 3, "Unselected timeline circles need white borders");
        ui.Click(X(1000), timeline.Y + 27); ui.Paint();
        Check(Color(1000) == firstColor, "Selection must retain the combo fill");
        Check(ui.Canvas.Circles.Any(c => c.Radius == 19 && c.Color == 0xFFA600
            && Math.Abs(c.X - X(1000)) < .01f), "Selected timeline note needs an orange ring");

        map.OriginalSections.Add(new() { Name = "Colours", Lines = { "Combo1:255,0,0", "Combo2:0,255,0", "Combo3:0,0,255" } });
        map.Fruits[2].OriginalLine = "300,192,2000,21,0,0:0:0:0:";
        ui.LoadDocument(map);
        ui.View.UpdateTransport(1500, 3000, true, false, false, null, null); ui.Paint();
        Check(Color(1000) == 0x00FF00 && Color(1500) == 0x00FF00 && Color(2000) == 0xFF0000,
            "Timeline colours must respect the beatmap NC skip");
        ui.View.ShowHitsoundingPage(); ui.Paint();
        var lane = ui.View.HitsoundingNotesLaneBounds;
        Check(ui.Canvas.Circles.Where(c => c.Filled && c.Radius > 10 && lane.Contains(c.X, c.Y))
            .OrderBy(c => c.X).Select(c => c.Color).SequenceEqual(new uint[] { 0x00FF00, 0x00FF00, 0xFF0000 }),
            "Hitsounding Notes must use the same NC groups and skips as the timeline");
    }

    public static void StackAndSelection()
    {
        var map = new MapDocument { DurationMs = 3000, IsDemo = false };
        map.Fruits.Add(new() { TimeMs = 1000, X = 100, SourceOrder = 0 });
        map.Fruits.Add(new() { TimeMs = 1000, X = 200, SourceOrder = 1 });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(1000, 3000, true, false, false, null, null); ui.Paint();
        var timeline = ui.View.ObjectTimelineBounds;
        float x = timeline.X + (float)((1000 - ui.View.ObjectTimelineStartMs) * ui.View.ObjectTimelinePixelsPerMs);
        float y = timeline.Y + 27;
        Check(ui.Canvas.Circles.Where(c => c.Radius == 19 && c.X == x && c.Color == 0xFFFFFF
            && c.Y >= timeline.Y && c.Y <= timeline.Bottom).Select(c => c.Y).SequenceEqual(new[] { y - 3, y }),
            "Stacked objects must retain white outlines on their separate vertical layers");
        ui.Click(x, y); ui.Paint();
        var rings = ui.Canvas.Circles.Where(c => !c.Filled && c.Radius == 19 && c.X == x
            && c.Y >= timeline.Y && c.Y <= timeline.Bottom).ToArray();
        Check(rings.Length == 3 && rings[^1].Color == 0xFFA600 && ui.View.SelectedObjectIds.Contains(map.Fruits[0].Id),
            "Selection highlights the foremost source object without changing chronological order");
    }

    public static void BreakEdgeEditing()
    {
        var map = new MapDocument { DurationMs = 5000, IsDemo = false };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 200 });
        map.Fruits.Add(new() { TimeMs = 1000, X = 100 });
        map.Fruits.Add(new() { TimeMs = 4000, X = 200 });
        OsuTimeline.AddBreak(map, 1200, 3250);
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(2500, 5000, true, false, false, null, null); ui.Paint();
        var timeline = ui.View.ObjectTimelineBounds;
        float X(double time) => timeline.X + (float)((time - ui.View.ObjectTimelineStartMs) * ui.View.ObjectTimelinePixelsPerMs);
        bool Band(uint color, double from, double to) => ui.Canvas.Fills.Any(f => f.Color == color
            && f.Bounds.Y == timeline.Y && Math.Abs(f.Bounds.X - X(from)) < .01f
            && Math.Abs(f.Bounds.Right - X(to)) < .01f);
        Check(Band(0xF1F1F1, 1000, 1200) && Band(0x858585, 1200, 3250)
            && Band(0xA7CFA1, 3250, 4000), "Break transitions must reach their surrounding objects");
        float y = timeline.Y + 40;
        ui.View.PointerMove(X(1200), y, false, false); ui.Paint();
        Check(ui.View.TimelineResizeCursor, "Break start needs a resize cursor");
        ui.View.PointerDown(X(1200), y, 0, false, false);
        ui.View.PointerMove(X(1600), y, false, false); ui.Paint();
        Check(Band(0x858585, 1600, 3250), "Break resize preview did not follow the pointer");
        ui.View.PointerUp(X(1600), y, 0); ui.Paint();
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1600, 3250)]),
            "Dragging the start did not edit the break range");
        ui.Key(90, ctrl: true);
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1200, 3250)]), "Break resize did not undo");
        ui.View.PointerDown(X(1200), y, 0, false, false);
        ui.View.PointerMove(X(1637), y, false, false); ui.Paint();
        Check(Band(0x858585, 1650, 3250), "Break resize preview must follow the timeline snap grid");
        ui.View.PointerUp(X(1637), y, 0);
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1650, 3250)]),
            "Break resize must save the snapped boundary");
        ui.Key(90, ctrl: true);
        ui.View.PointerDown(X(1200), y, 0, false, false);
        ui.View.PointerMove(X(1700), y, false, false);
        ui.Key(27);
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1200, 3250)]), "Esc did not cancel break resize");
        ui.View.PointerDown(X(3250), y, 0, false, false);
        ui.View.PointerMove(X(1300), y, false, false);
        ui.View.PointerUp(X(1300), y, 0); ui.Paint();
        Check(OsuTimeline.Breaks(ui.View.Document).Count == 0, "A break shortened below the minimum must disappear");
        ui.Key(90, ctrl: true);
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1200, 3250)]), "Shortened break deletion did not undo");
    }

    public static void OverlappingBreakEditing()
    {
        var map = new MapDocument { DurationMs = 8000, IsDemo = false };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 200 });
        map.Fruits.AddRange([new() { TimeMs = 1000, X = 100 }, new() { TimeMs = 7000, X = 200 }]);
        OsuTimeline.AddBreak(map, 2000, 3000);
        OsuTimeline.AddBreak(map, 4000, 5000);
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(3500, 8000, true, false, false, null, null); ui.Paint();
        var timeline = ui.View.ObjectTimelineBounds;
        float X(double time) => timeline.X + (float)((time - ui.View.ObjectTimelineStartMs) * ui.View.ObjectTimelinePixelsPerMs);
        float y = timeline.Y + 40;
        foreach (var edge in new[] { (From: 3000, To: 4500), (From: 4000, To: 2500) })
        {
            ui.View.PointerDown(X(edge.From), y, 0, false, false);
            ui.View.PointerMove(X(edge.To), y, false, false); ui.Paint();
            Check(ui.Canvas.Fills.Count(f => f.Color == 0x858585 && f.Bounds.Y == timeline.Y) == 1,
                "Overlapping edge previews must draw one break core.");
            Check(ui.View.Document.ContentEquals(map), "A merged preview must leave committed Events unchanged.");
            ui.Key(27);
            Check(ui.View.Document.ContentEquals(map), "Escape must cancel the merge.");
            ui.View.PointerDown(X(edge.From), y, 0, false, false);
            ui.View.PointerMove(X(edge.To), y, false, false);
            ui.View.PointerUp(X(edge.To), y, 0); ui.Paint();
            Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(2000, 5000)]),
                "Dragging either edge across another break must merge their ranges.");
            ui.Key('Z', ctrl: true);
            Check(ui.View.Document.ContentEquals(map), "One undo must restore both original breaks.");
            ui.Key('Y', ctrl: true);
            Check(OsuTimeline.Breaks(ui.View.Document).Count == 1, "Redo must restore the merge.");
            ui.Key('Z', ctrl: true);
        }
        var overview = ui.Canvas.Fills.Single(f => f.Color == 0x141922).Bounds;
        float OverviewX(double time) => overview.X + (float)(time / ui.View.TimelineDurationMs) * overview.Width;
        ui.View.PointerDown(OverviewX(2900), overview.Y + 25, 0, true, false);
        ui.View.PointerMove(OverviewX(4100), overview.Y + 25, true, false);
        ui.View.PointerUp(OverviewX(4100), overview.Y + 25, 0); ui.Paint();
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(2000, 5000)]),
            "Overview Shift-drag must merge all intersected breaks.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.ContentEquals(map), "Overview merge must undo in one step.");
        ui.ClickText(FruitsAtelier.Localization.Strings.Get("timeline.insertBreak"));
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1200, 6250)]),
            "Insert Break Time must merge shorter breaks in the same gap.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.ContentEquals(map), "Insert merge must undo in one step.");
    }

    public static void InsertBreakButton()
    {
        var map = new MapDocument { DurationMs = 5000, IsDemo = false };
        map.Fruits.Add(new() { TimeMs = 1000, X = 100 });
        map.Fruits.Add(new() { TimeMs = 4000, X = 200 });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(2500, 5000, true, false, false, null, null); ui.Paint();
        ui.ClickText(FruitsAtelier.Localization.Strings.Get("timeline.insertBreak"));
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1200, 3250)]),
            "Insert Break Time must use the gap between surrounding objects and the next object's approach time");
        ui.ClickText(FruitsAtelier.Localization.Strings.Get("timeline.insertBreak"));
        Check(OsuTimeline.Breaks(ui.View.Document).Count == 1, "Insert Break Time duplicated an overlapping break");
        ui.Key(90, ctrl: true);
        Check(OsuTimeline.Breaks(ui.View.Document).Count == 0, "Inserted break did not undo");
        map.Fruits[0].TimeMs = 1000.67639257296;
        ui.LoadDocument(map);
        ui.View.UpdateTransport(2500, 5000, true, false, false, null, null); ui.Paint();
        ui.ClickText(FruitsAtelier.Localization.Strings.Get("timeline.insertBreak"));
        Check(OsuTimeline.Breaks(ui.View.Document).SequenceEqual([new BreakPeriod(1200, 3250)]),
            "Fractional recovery must use the same truncated boundary as osu saves");
    }

    public static void PreviewPointMenu()
    {
        var map = new MapDocument { DurationMs = 5000, IsDemo = false };
        map.Fruits.Add(new() { TimeMs = 3000, X = 100 });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(2500, 5000, true, false, false, null, null); ui.Paint();
        ui.ClickText(FruitsAtelier.Localization.Strings.Get("timeline.timingMenu"));
        Check(ui.Canvas.Texts.Any(t => t.Value == FruitsAtelier.Localization.Strings.Get("timeline.setPreviewPoint")),
            "Timing menu did not open");
        ui.ClickText(FruitsAtelier.Localization.Strings.Get("timeline.setPreviewPoint"));
        Check(OsuTimeline.PreviewTime(ui.View.Document) == 2500 && ui.View.IsDirty, "Timing menu did not set the preview point");
        Check(ui.Canvas.Lines.Any(l => l.Color == 0xFFD34A), "New preview point was not drawn");
        ui.Key(90, ctrl: true);
        Check(OsuTimeline.PreviewTime(ui.View.Document) is null && !ui.Canvas.Lines.Any(l => l.Color == 0xFFD34A),
            "Preview point did not undo");
        ui.Key(89, ctrl: true);
        Check(OsuTimeline.PreviewTime(ui.View.Document) == 2500, "Preview point did not redo");
    }

    public static void DetailMarkers()
    {
        var map = new MapDocument { DurationMs = 5000, IsDemo = false };
        map.TimingPoints.Add(new() { TimeMs = 1500, BeatLengthMs = 500 });
        map.TimingPoints.Add(new() { TimeMs = 1800, BeatLengthMs = -100, Uninherited = false, Volume = 80 });
        map.TimingPoints.Add(new() { TimeMs = 1900, BeatLengthMs = -100, Uninherited = false, Volume = 100 });
        map.Fruits.Add(new() { TimeMs = 1800, X = 100 });
        OsuTimeline.AddBreak(map, 1500, 2200);
        SongSetup.Set(map, "General", "PreviewTime", "1800");
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(1800, 5000, true, false, false, null, null); ui.Paint();
        var overview = ui.Canvas.Fills.Single(f => f.Color == 0x141922).Bounds;
        float previewX = overview.X + (float)(1800d / ui.View.TimelineDurationMs) * overview.Width;
        Check(ui.Canvas.Lines.Any(l => l.Color == 0xFFD34A && Math.Abs(l.X1 - previewX) < .01f
            && l.Y1 == overview.Y - 3 && l.Y2 == overview.Bottom + 2 && l.Width == 2), "Preview marker must span the full overview height");
        var timeline = ui.View.ObjectTimelineBounds;
        var plot = ui.View.CanvasPlotBounds;
        foreach (uint color in new uint[] { 0xEA2222, 0x7BC600 })
        {
            Check(ui.Canvas.Lines.Any(l => l.Color == color && l.Y1 == timeline.Y && l.Y2 == timeline.Bottom - 1),
                "Timing marker missing from the upper timeline");
            Check(!ui.Canvas.Lines.Any(l => l.Color == color && l.X1 == plot.X - 70 && l.X2 == plot.X),
                "Canvas time axis should only show break bands");
        }
        var fruit = ui.Canvas.Circles.Single(c => !c.Filled && c.Radius == 19 && c.Y == timeline.Y + 27);
        Check(ui.Canvas.Lines.Any(l => l.Color == 0x7BC600 && l.Y1 == timeline.Y
            && Math.Abs(l.X1 - fruit.X) < .01f), "Upper timing marker and object center must share the same time coordinate");
        Check(ui.Canvas.Fills.Any(f => f.Color == 0x858585 && f.Bounds.Y == timeline.Y
            && f.Bounds.Height == timeline.Height - 1), "Break must fill the upper timeline height");
        Check(ui.Canvas.Fills.Any(f => f.Color == 0x858585 && f.Bounds.X == plot.X - 70
            && f.Bounds.Right == plot.X && f.Bounds.Y >= plot.Y && f.Bounds.Bottom <= plot.Bottom),
            "Break must be clipped to the canvas time axis");
        Check(ui.Canvas.Texts.Any(t => t.Value == FruitsAtelier.Localization.Strings.Get("timeline.breakLabel")),
            "Visible break needs a label");
    }

    public static void TransportControls()
    {
        var map = new MapDocument { DurationMs = 5000, IsDemo = false, AudioPath = "fixture.wav" };
        map.Fruits.Add(new() { TimeMs = 750, X = 100 });
        var ui = new Ui(overview: false);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(1000, 5000, true, false, false, null, map.AudioPath); ui.Paint();
        var area = ui.Canvas.Fills.Single(f => f.Color == 0x141922).Bounds;
        var test = ui.View.TestplayButtonBounds;
        Check(test.Right < area.X && test.Y >= area.Y && test.Bottom <= area.Bottom, "Transport controls must sit left of the timeline");
        Check(ui.View.TimeDisplayBounds.Right < ui.View.TransportButtonBounds(0).X, "Time display must sit left of transport controls");
        Check(Math.Abs(ui.View.TimeDisplayBounds.Y + ui.View.TimeDisplayBounds.Height / 2 - test.Y - test.Height / 2) < .01,
            "Time display and transport controls must share a row");
        var currentLabel = ui.Canvas.Texts.Single(t => t.X == 20 && t.Y >= ui.View.TimeDisplayBounds.Y
            && t.Y < ui.View.TimeDisplayBounds.Bottom);
        var durationLabel = ui.Canvas.Texts.Single(t => t.Value.StartsWith("/ ") && t.X > currentLabel.X && t.X < 210);
        Check(Math.Abs(currentLabel.Y - durationLabel.Y) <= 4, "Time display should use one line");
        var percentage = ui.Canvas.Texts.Single(t => t.Value.EndsWith('%')
            && t.X > durationLabel.X && t.X < ui.View.TimeDisplayBounds.Right && t.Y >= currentLabel.Y
            && t.Y < ui.View.TimeDisplayBounds.Bottom);
        Check(percentage.X >= durationLabel.X + durationLabel.MaxWidth
            && percentage.X + percentage.MaxWidth < ui.View.TransportButtonBounds(0).X
            && Math.Abs(percentage.Y - currentLabel.Y) <= 4,
            "Progress should sit beside the duration on the transport row");
        float durationX = durationLabel.X;
        ui.View.UpdateTransport(1888, 5000, true, false, false, null, map.AudioPath); ui.Paint();
        Check(ui.Canvas.Texts.Any(t => t.Value.StartsWith("/ ") && t.X == durationX),
            "Total duration shifted when the current timestamp changed");
        Check(!ui.Canvas.Texts.Any(t => t.Value == FruitsAtelier.Localization.Strings.Get("testplay.start")), "Old Testplay button remains above the timeline");
        int toggles = 0, pauses = 0; double? seek = null;
        ui.View.RequestTogglePlayback = () => toggles++;
        ui.View.RequestPausePlayback = () => pauses++;
        ui.View.RequestSeek = time => seek = time;
        float y = test.Y + test.Height / 2;
        ui.Click(test.X - 147 + 21, y);
        Check(toggles == 1, "Play control did not start playback");
        ui.View.UpdateTransport(1200, 5000, true, true, false, null, map.AudioPath); ui.Paint();
        ui.Click(test.X - 98 + 21, y);
        Check(pauses == 1, "Pause control did not pause playback");
        ui.Click(test.X - 49 + 21, y);
        Check(pauses == 2 && seek == 0 && ui.View.PlayheadMs == 0, "Stop control did not pause and seek to the start");
        ui.View.UpdateTransport(0, 5000, true, false, false, null, map.AudioPath); ui.Paint();
        ui.Click(test.X + 21, y);
        Check(ui.View.IsTestplaying, "Test control did not enter testplay");
        ui.View.StopTestplay();
    }

    private sealed class Clock : TimeProvider
    {
        private long ticks;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => ticks;
        public void Advance(int ms) => ticks += ms;
    }

    public static void Run()
    {
        var clock = new Clock();
        var map = new MapDocument { DurationMs = 5000, IsDemo = false };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Effects = 1 });
        map.TimingPoints.Add(new() { TimeMs = 500, BeatLengthMs = -100, Uninherited = false, Effects = 1 });
        map.TimingPoints.Add(new() { TimeMs = 1000, BeatLengthMs = -100, Uninherited = false, Effects = 0 });
        map.Fruits.Add(new() { TimeMs = 750, X = 100 });
        OsuTimeline.AddBreak(map, 1500, 2000);
        OsuTimeline.ToggleBookmark(map, 2500);
        var ui = new Ui(overview: false, timeProvider: clock);
        ui.LoadDocument(map);
        var area = ui.Canvas.Fills.Single(f => f.Color == 0x141922).Bounds;
        Check(ui.Canvas.Lines.Any(l => l.Color == 0xEA2222 && l.Y1 == area.Y + 2), "Red timing point missing");
        Check(ui.Canvas.Lines.Any(l => l.Color == 0x7BC600 && l.Y1 == area.Y + 2), "Green timing point missing");
        float X(double time) => area.X + (float)(time / ui.View.TimelineDurationMs) * area.Width;
        var kiai = ui.Canvas.Fills.Where(f => f.Color == 0xD89532 && f.Bounds.Y < area.Y + 20
            && f.Bounds.Bottom > area.Y + 20).ToArray();
        Check(kiai.Length == 1 && Math.Abs(kiai[0].Bounds.X - X(0)) < .01f
            && Math.Abs(kiai[0].Bounds.Right - X(1000)) < .01f
            && kiai[0].Bounds.Y < area.Y + 20 && kiai[0].Bounds.Bottom > area.Y + 20,
            "Kiai must span the complete timing interval across notes and timing points");
        Check(ui.Canvas.Fills.Any(f => f.Color == 0xBCB1AE && f.Bounds.Y < area.Y + 20 && f.Bounds.Bottom > area.Y + 20),
            "Break span must straddle the timeline");
        Check(ui.Canvas.Lines.Any(l => l.Color == 0x4B9EF5 && l.Y1 == area.Y + 20), "Bookmark must join the timeline");
        var calls = ui.Canvas.PaintCalls;
        int red = calls.FindIndex(c => c.Line is { Color: 0xEA2222, Y1: var y } && y == area.Y + 2);
        int green = calls.FindIndex(c => c.Line is { Color: 0x7BC600, Y1: var y } && y == area.Y + 2);
        int bookmark = calls.FindIndex(c => c.Line is { Color: 0x4B9EF5, Y1: var y } && y == area.Y + 20);
        int center = calls.FindIndex(c => c.Line is { Color: 0xA0A0A0, Y1: var y, Y2: var y2 } && y == area.Y + 20 && y2 == y);
        int kiaiFill = calls.FindIndex(c => c.Color == 0xD89532 && c.FillBounds is { Y: var y }
            && y < area.Y + 20 && c.FillBounds.Value.Bottom > area.Y + 20);
        int breakFill = calls.FindIndex(c => c.Color == 0xBCB1AE && c.FillBounds is { Y: var y } && y < area.Y + 20);
        Check(red >= 0 && green >= 0 && bookmark >= 0 && center >= 0 && kiaiFill >= 0 && breakFill >= 0
            && center < kiaiFill && center < breakFill && kiaiFill < red && breakFill < red
            && kiaiFill < green && breakFill < green && kiaiFill < bookmark && breakFill < bookmark,
            "Timeline layers are out of order");
        Check(new[] { red, green, bookmark, center, kiaiFill, breakFill }.All(i => calls[i].Opacity == .8f),
            "Timeline markers must use 80% opacity");
        ui.View.PointerDown(X(2500), area.Y + 34, 0, false, true);
        ui.View.PointerUp(X(2500), area.Y + 34, 0);
        Check(OsuTimeline.Bookmarks(ui.View.Document).Count == 0, "Ctrl-click did not remove bookmark");
        ui.View.PointerDown(X(3000), area.Y + 25, 0, true, false);
        ui.View.PointerMove(X(3500), area.Y + 25, true, false);
        ui.View.PointerUp(X(3500), area.Y + 25, 0);
        Check(OsuTimeline.Breaks(ui.View.Document).Count == 2, "Shift-drag did not add break");
        ui.View.PointerDown(X(1700), area.Y + 25, 2, false, false);
        Check(OsuTimeline.Breaks(ui.View.Document).Count == 1, "Right-click did not remove break");
        ui.Key(90, ctrl: true);
        Check(OsuTimeline.Breaks(ui.View.Document).Count == 2, "Break removal did not undo");
        int bookmarkCount = OsuTimeline.Bookmarks(ui.View.Document).Count;
        ui.Key(66, ctrl: true);
        Check(OsuTimeline.Bookmarks(ui.View.Document).Count == bookmarkCount + 1, "Ctrl+B did not add a bookmark");
        ui.Key(66, ctrl: true, shift: true);
        Check(OsuTimeline.Bookmarks(ui.View.Document).Count == bookmarkCount, "Ctrl+Shift+B did not remove the nearest bookmark");
        Toolbar();
        ui.View.LibrarySettings.BookmarkToolbarOffsetX = 0;
        OsuTimeline.ClearBookmarks(ui.View.Document);
        ui.Key(114);
        Check(ui.View.TimingPageVisible, "Timing panel opens for bookmark controls");
        area = ui.Canvas.Fills.Single(f => f.Color == 0x141922).Bounds;
        Toolbar();

        void Toolbar()
        {
            ui.View.PointerLeave(); ui.Paint();
            ui.View.PointerMove(area.X + 20, area.Y + 10, false, false); ui.Paint();
            clock.Advance(250); ui.Paint();
            Check(!ui.Canvas.Images.Any(i => i.Path.EndsWith("toolbar-panel.png", StringComparison.Ordinal)), "Toolbar appeared before the hover delay");
            clock.Advance(125); ui.Paint();
            Check(Math.Abs(ui.View.BookmarkToolbarOpacity - .5f) < .001f, "Bookmark toolbar did not reach half opacity at 375 ms");
            Check(ui.View.BookmarkToolbarNeedsRedraw, "Bookmark fade stopped requesting frames midway");
            clock.Advance(125);
            Check(ui.View.BookmarkToolbarOpacity == 1, "Bookmark toolbar did not reach full opacity at 500 ms");
            Check(ui.View.BookmarkToolbarNeedsRedraw, "Hover deadline did not request a frame");
            ui.Paint();
            Check(!ui.View.BookmarkToolbarNeedsRedraw, "Visible toolbar kept requesting frames");
            var first = ui.Canvas.Images.Single(i => i.Path.EndsWith("toolbar-panel.png", StringComparison.Ordinal)).Bounds;
            Check(first.Bottom <= area.Y - 4, "Bookmark toolbar overlaps the editable timeline");
            Check(Math.Abs(first.X - (area.X + 8)) < .01f,
                "Bookmark toolbar is not left aligned above the timeline");
            Check(ui.Canvas.Texts.Any(t => t.Value == FruitsAtelier.Localization.Strings.Get("timeline.bookmark.resetLabel")
                && t.Y == first.Y + 8), "Reset label is not vertically aligned with its icon");
            Check(ui.Canvas.Fills.Where(f => f.Color is 0x19232D or 0x405065)
                .All(f => f.Bounds.Y >= first.Y + 5 && f.Bounds.Bottom <= first.Bottom - 5),
                "Bookmark button backgrounds protrude past the panel");
            Check(File.Exists(ui.Canvas.Images.Single(i => i.Bounds == first).Path), "Generated toolbar asset was not packaged");
            ui.View.PointerMove(first.X + 37, first.Y + 17, false, false); ui.Paint();
            Check(ui.Canvas.Texts.Any(t => t.Value == FruitsAtelier.Localization.Strings.Get("shortcuts.hint",
                FruitsAtelier.Localization.Strings.Get("timeline.bookmark.addHint"), OperatingSystem.IsMacOS() ? "Cmd + B" : "Ctrl + B")), "Bookmark tooltip missing");
            ui.View.PointerMove(area.Right - 10, area.Y + 10, false, false); ui.Paint();
            var second = ui.Canvas.Images.Single(i => i.Path.EndsWith("toolbar-panel.png", StringComparison.Ordinal)).Bounds;
            Check(first == second, "Bookmark toolbar followed the mouse");
            ui.View.PointerDown(area.Right - 10, area.Y + 10, 0, false, false); ui.Paint();
            Check(ui.Canvas.Images.Any(i => i.Path.EndsWith("toolbar-panel.png", StringComparison.Ordinal)),
                "Bookmark toolbar disappeared while holding the timeline");
            ui.View.PointerUp(area.Right - 10, area.Y + 10, 0); ui.Paint();
            int currentBookmark = (int)Math.Round(ui.View.PlayheadMs);
            void Press(float x)
            {
                ui.View.PointerDown(x, first.Y + 17, 0, false, false);
                ui.View.PointerUp(x, first.Y + 17, 0);
                ui.Paint();
            }
            Press(first.X + 37);
            Check(OsuTimeline.Bookmarks(ui.View.Document).Contains(currentBookmark), "Add button failed");
            Press(first.X + 73);
            Check(!OsuTimeline.Bookmarks(ui.View.Document).Contains(currentBookmark), "Remove button failed");
            OsuTimeline.AddBookmark(ui.View.Document, 1000);
            OsuTimeline.AddBookmark(ui.View.Document, 2500);
            ui.Click(X(1500), area.Y + 20);
            ui.View.PointerMove(first.X + 109, first.Y + 17, false, false); ui.Paint();
            Press(first.X + 109);
            Check(ui.View.PlayheadMs == 1000, "Previous bookmark button failed");
            Press(first.X + 145);
            Check(ui.View.PlayheadMs == 2500, "Next bookmark button failed");
            ui.Click(X(1500), area.Y + 20);
            ui.Key(37, ctrl: true);
            Check(ui.View.PlayheadMs == 1000, "Ctrl+Left did not seek previous bookmark");
            ui.Key(39, ctrl: true);
            Check(ui.View.PlayheadMs == 2500, "Ctrl+Right did not seek next bookmark");
            Press(first.X + 211);
            Check(OsuTimeline.Bookmarks(ui.View.Document).Count == 0, "Reset button failed");
            ui.Key(90, ctrl: true);
            Check(OsuTimeline.Bookmarks(ui.View.Document).Count == 2, "Reset did not undo");
            var content = ui.View.Document.DeepClone();
            bool dirty = ui.View.IsDirty;
            ui.View.PointerMove(area.X + 20, area.Y + 10, false, false);
            clock.Advance(500); ui.Paint();
            ui.View.PointerDown(first.X + 7, first.Y + 17, 0, false, false);
            Check(ui.View.WantsCapture, "Bookmark handle did not capture the pointer");
            ui.View.PointerMove(first.X + 47, first.Y - 83, false, false);
            ui.View.PointerUp(first.X + 47, first.Y - 83, 0);
            ui.View.PointerMove(first.X + 47, first.Y + 17, false, false); ui.Paint();
            var moved = ui.Canvas.Images.Single(i => i.Path.EndsWith("toolbar-panel.png", StringComparison.Ordinal)).Bounds;
            Check(moved.X == first.X + 40 && moved.Y == first.Y && !ui.View.WantsCapture, "Bookmark toolbar did not retain horizontal movement at its fixed height");
            Check(content.ContentEquals(ui.View.Document) && dirty == ui.View.IsDirty, "Dragging bookmarks changed content");
            ui.View.PointerLeave(); ui.Paint();
            Check(!ui.Canvas.Images.Any(i => i.Path.EndsWith("toolbar-panel.png", StringComparison.Ordinal)), "Toolbar stayed visible after mouse exit");
        }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
