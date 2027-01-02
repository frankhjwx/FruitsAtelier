using FruitsAtelier.Core;
using FruitsAtelier.Localization;

internal static class DistanceEditingTests
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Near(double expected, double actual) => Check(Math.Abs(expected - actual) < .002, $"Expected {expected}, got {actual}");
    private static MapDocument Fruits()
    {
        var map = new MapDocument { DurationMs = 10000, SliderMultiplier = 1.4, IsDemo = false };
        foreach (var (time, x) in new[] { (1000, 100), (1500, 240), (2000, 380) }) map.Fruits.Add(new Fruit { TimeMs = time, X = x });
        map.TimingPoints.Add(new TimingPoint { TimeMs = 0, BeatLengthMs = -25, Uninherited = false });
        return map;
    }

    public static void NumericFields()
    {
        var ui = new Ui(); ui.LoadDocument(Fruits()); ui.ClickMap(1500, 240);
        var original = ui.View.Document.DeepClone();
        Near(1, ui.View.DistanceReadout.Previous!.Value);
        Input(ui, false, ".5");
        Near(170, ui.View.Document.Fruits[1].X);
        Near(.5, ui.View.DistanceReadout.Previous!.Value);
        Near(1500, ui.View.Document.Fruits[1].TimeMs);
        ui.Key('Z', ctrl: true); Check(original.ContentEquals(ui.View.Document), "DS undo changed other content");
        ui.Key('Y', ctrl: true); Near(170, ui.View.Document.Fruits[1].X); ui.ClickMap(1500, 170);
        Check(ui.View.NextDistanceFieldBounds is null, "Next DS remains editable");
        var panel = ui.View.MovementOverlayBounds!.Value;
        ui.Click(panel.Right - 8, panel.Y + 8);
        Check(ui.View.IsEditingText, "Whole panel did not start editing");
        ui.View.PointerDoubleClick(panel.Right - 8, panel.Y + 8, false, false); ui.Paint();
        ui.Key('A', ctrl: true); ui.Type(".75"); ui.Paint(); Near(205, ui.View.Document.Fruits[1].X);
        Near(.75, ui.View.DistanceReadout.Previous!.Value);
        ui.Key(27); Near(170, ui.View.Document.Fruits[1].X);
        Input(ui, false, "4"); Near(170, ui.View.Document.Fruits[1].X);
        Check(ui.View.IsEditingText, "Out-of-bounds DS silently committed"); ui.Key(27);
        Input(ui, false, "-1"); Near(170, ui.View.Document.Fruits[1].X); ui.Key(27);
        ui.Click(panel.X + 8, panel.Y + 8);
        var slider = ui.View.DistanceSliderBounds!.Value;
        ui.View.PointerDown(slider.X, slider.Y + 10, 0, false, false); ui.Paint();
        Near(100, ui.View.Document.Fruits[1].X);
        ui.View.PointerMove(slider.X + slider.Width * .46f, slider.Y + 10, false, false); ui.Paint();
        var ratio = ui.View.DistanceReadout.Previous!.Value;
        Near(Math.Round(ratio, 1), ratio);
        Check(ui.View.Document.Fruits[1].X > 100, "Slider lost original direction after zero");
        ui.View.SetModifiers(false, true);
        ui.View.PointerMove(slider.X + slider.Width * .46f, slider.Y + 10, true, false); ui.Paint();
        ratio = ui.View.DistanceReadout.Previous!.Value;
        Near(1.35, ratio);
        ui.View.PointerUp(slider.X + slider.Width * .46f, slider.Y + 10, 0); ui.Paint();
        Near(1.35, ui.View.DistanceReadout.Previous!.Value);
        ui.View.SetModifiers(false, false);
        Check(ui.Canvas.Texts.Any(t => t.Value == ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)), "DS input is not formatted to two decimals");
        ui.Key('Z', ctrl: true); Near(170, ui.View.Document.Fruits[1].X);
        Check(!ui.View.IsEditingText, "Immediate DS undo left the input active");
        ui.Key('Y', ctrl: true); Near(289, ui.View.Document.Fruits[1].X);
        ui.Key('Z', ctrl: true); Near(170, ui.View.Document.Fruits[1].X);
        ui.ClickMap(1500, 170); ui.Click(panel.X + 8, panel.Y + 8);
        ui.Key('Z', ctrl: true); Near(170, ui.View.Document.Fruits[1].X);
        ui.ClickMap(1500, 170); ui.Click(panel.X + 8, panel.Y + 8); ui.Key('A', ctrl: true); ui.Type(".8"); ui.Paint();
        Near(212, ui.View.Document.Fruits[1].X);
        ui.View.CancelInteraction(); ui.Paint(); Near(170, ui.View.Document.Fruits[1].X);
        ui.Click(panel.X + 8, panel.Y + 8); ui.Key('A', ctrl: true); ui.Type(".9"); ui.Paint();
        ui.ClickMap(2200, 100); Near(226, ui.View.Document.Fruits[1].X);
        ui.Key('Z', ctrl: true); Near(170, ui.View.Document.Fruits[1].X);
        ui.ClickMap(1500, 170);
        ui.Key('L'); Check(ui.View.PreviousDistanceFieldBounds is null, "Locked note still exposes DS editing");
    }

    public static void XCoordinate()
    {
        foreach (string language in Strings.AvailableLanguages)
        {
            Strings.SetLanguage(language);
            var map = Fruits(); map.Fruits[0].X = 100.25;
            var ui = new Ui(); ui.LoadDocument(map); ui.ClickMap(1000, 100.25);
            var original = ui.View.Document.DeepClone();
            var initialField = ui.View.XCoordinateFieldBounds!.Value;
            double playhead = ui.View.PlayheadMs;
            Check(ui.Canvas.Texts.Any(t => t.Value == "X: 100"), "Idle X readout is missing");
            Check(!ui.Canvas.Outlines.Any(o => o.Bounds.Y >= initialField.Y && o.Bounds.Bottom <= initialField.Bottom), "Idle X row displays an input border");
            foreach (float offset in new[] { 8f, initialField.Width / 2, initialField.Width - 8 })
            {
                ui.Click(initialField.X + offset, initialField.Y + 8);
                Check(ui.View.IsEditingText && !ui.View.WantsCapture, "X row click fell through to the canvas");
                Near(playhead, ui.View.PlayheadMs);
                ui.Click(initialField.X + offset, initialField.Y + 8);
                Near(playhead, ui.View.PlayheadMs);
                ui.Key(27);
                Check(ui.Canvas.Texts.Any(t => t.Value == "X: 100"), "Closing X input did not restore the readout");
            }
            ui.Click(initialField.X + 8, initialField.Y + 8); ui.Key(13);
            Check(original.ContentEquals(ui.View.Document), "Focusing X rounded existing geometry");
            Check(ui.View.PreviousDistanceFieldBounds is null, "First fruit unexpectedly has previous DS");
            EditX("256");
            Near(256, ui.View.Document.Fruits[0].X);
            ui.Type("."); ui.Paint(); Near(256, ui.View.Document.Fruits[0].X);
            Check(ui.Canvas.Texts.Any(t => t.Value == "256" && t.X > initialField.X && t.Y > initialField.Y), "X input accepted a decimal point");
            Near(1000, ui.View.Document.Fruits[0].TimeMs);
            Check(ui.View.DistanceSliderBounds is null, "X editing exposed a slider");
            ui.Key(13); ui.Key('Z', ctrl: true);
            Check(original.ContentEquals(ui.View.Document), "X undo changed other content");
            ui.Key('Y', ctrl: true); Near(256, ui.View.Document.Fruits[0].X);
            ui.ClickMap(1000, 256);
            EditX("999"); Near(512, ui.View.Document.Fruits[0].X); ui.Key(13);
            EditX("-10"); Near(0, ui.View.Document.Fruits[0].X); ui.Key(27);
            Near(512, ui.View.Document.Fruits[0].X);
            EditX("-10"); ui.Key(13); Near(0, ui.View.Document.Fruits[0].X);
            EditX("-"); ui.Key(13);
            Check(ui.View.IsEditingText, "Invalid X silently committed"); ui.Key(27);
            Near(0, ui.View.Document.Fruits[0].X);
            EditX("123"); ui.View.CancelInteraction(); ui.Paint(); Near(0, ui.View.Document.Fruits[0].X);
            EditX("200"); ui.Key('Z', ctrl: true); Near(0, ui.View.Document.Fruits[0].X);
            ui.Key('Y', ctrl: true); Near(200, ui.View.Document.Fruits[0].X);
            ui.ClickMap(1500, 240);
            EditX("300");
            var ds = ui.View.PreviousDistanceFieldBounds!.Value;
            ui.Click(ds.X + 8, ds.Y + 8); ui.Key('A', ctrl: true); ui.Type(".5"); ui.Paint();
            Near(270, ui.View.Document.Fruits[1].X);
            EditX("320"); ui.Key(13); Near(320, ui.View.Document.Fruits[1].X);
            ui.Key('L'); Check(ui.View.XCoordinateFieldBounds is null, "Locked note exposes X editing");
            playhead = ui.View.PlayheadMs;
            ui.Click(initialField.X + 10, initialField.Y + 8);
            Near(playhead, ui.View.PlayheadMs);
            Check(!ui.View.IsEditingText && !ui.View.WantsCapture, "Locked X row passed the click to the canvas");

            void EditX(string text)
            {
                var field = ui.View.XCoordinateFieldBounds ?? throw new Exception("X field missing");
                ui.Click(field.X + 8, field.Y + 8); ui.Key('A', ctrl: true); ui.Type(text); ui.Paint();
            }
        }
        Strings.SetLanguage("en");
    }

    public static void WholeSlider()
    {
        foreach (bool imported in new[] { true, false })
        foreach (double time in new[] { 1000d, 2000d })
        {
            var map = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[Difficulty]\nSliderMultiplier:1\nSliderTickRate:1\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n70,192,500,1,0\n120,192,1000,2,0,L|220:192,2,100\n320,192,2500,1,0\n");
            var id = map.ImportedSliders.Single().Id;
            if (!imported) ImportedSliderEditing.ConvertToTrack(map, id);
            var ui = new Ui(); ui.LoadDocument(map);
            ui.ClickMap(time, 120);
            Check(ui.View.SelectedObjectIds.SequenceEqual([id]) && !ui.View.IsDirty, "Click did not select the whole slider.");
            Near(.5, ui.View.DistanceReadout.Previous!.Value);
            Near(2, ui.View.DistanceReadout.Next!.Value);
            foreach (var (key, value) in new[] { ("assist.previous", .5), ("assist.next", 2d) })
                Check(ui.Canvas.Texts.Count(t => t.Value == Strings.Get(key, Strings.Get("assist.ratio", value))) >= 2,
                    "Corner and movement distances disagree for a repeated slider.");
            ui.View.PointerDoubleClick(ui.Plot.X + ui.Plot.Width * 120 / 512,
                ui.Plot.Bottom - (float)((time - ui.View.ViewStartMs) * ui.View.PixelsPerMs), false, false);
            ui.Paint();
            Near(time, ui.View.PlayheadMs);
            Check(!ui.View.IsDirty && ui.View.Document.ImportedSliders.Count == (imported ? 1 : 0),
                "Double-clicking changed the slider.");
        }
    }

    public static void SliderPoints()
    {
        foreach (bool imported in new[] { false, true })
        foreach (string point in new[] { "head", "droplet", "tail" })
        {
            if (imported && point == "droplet") continue;
            var map = Fruits(); map.Fruits.RemoveRange(1, 2); map.Fruits[0].TimeMs = 500; map.Fruits[0].X = 40;
            map.TimingPoints.Clear(); map.SliderTickRate = 4;
            map.TimingPoints.Add(new TimingPoint { TimeMs = 0, BeatLengthMs = -50, Uninherited = false });
            Guid source;
            if (imported)
            {
                var slider = new ImportedSlider { TimeMs = 1000, X = 100, Y = 192, PathType = 'L', PixelLength = 280, SpanCount = 1 };
                slider.ControlPoints.AddRange([new(100, 192), new(380, 192)]); map.ImportedSliders.Add(slider); source = slider.Id;
                ImportedSliderEditing.ConvertToTrack(map, slider.Id);
            }
            else
            {
                var track = new CurveTrack { Kind = CurveKind.Linear };
                track.Nodes.AddRange([new Anchor { TimeMs = 1000, X = 100 }, new Anchor { TimeMs = 2000, X = 300 }]);
                map.Tracks.Add(track); source = track.Id;
            }
            var converted = CatchStreamConverter.Convert(map);
            Check(converted.Success, "Slider fixture did not convert");
            var objects = converted.Objects.Where(o => o.Kind is CatchObjectKind.Fruit or CatchObjectKind.Droplet).OrderBy(o => o.TimeMs).ToArray();
            var target = point switch
            {
                "head" => objects.First(o => o.SourceId == source),
                "tail" => objects.Last(o => o.SourceId == source),
                _ => objects.First(o => o.SourceId == source && o.Kind == CatchObjectKind.Droplet)
            };
            var reference = objects[Array.IndexOf(objects, target) - 1];
            double ratio = DistanceSnap.Ratio(new(reference.TimeMs, reference.X), new(target.TimeMs, target.X), DistanceSnap.BaseVelocity(map, reference.TimeMs))!.Value * .9;
            var ui = new Ui(); ui.LoadDocument(map); ui.ClickMap(target.TimeMs, target.X);
            ui.ClickMap(target.TimeMs, target.X);
            var original = ui.View.Document.DeepClone();
            if (point == "droplet") CheckTickHighlight(ui, target);
            Check(ui.View.PreviousDistanceFieldBounds is not null, $"{point} was not individually selected");
            ratio = Math.Round(ratio, 2);
            Input(ui, false, ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            Check(!ui.View.IsEditingText, $"{imported}/{point} DS was rejected");
            var result = CatchStreamConverter.Convert(ui.View.Document);
            var moved = result.Objects.Single(o => o.SourceId == source && o.Kind == target.Kind && Math.Abs(o.TimeMs - target.TimeMs) < .001);
            Near(reference.X + Math.Sign(target.X - reference.X) * (target.TimeMs - reference.TimeMs) * DistanceSnap.BaseVelocity(map, reference.TimeMs) * ratio, moved.X);
            Near(ratio, ui.View.DistanceReadout.Previous!.Value);
            if (point == "droplet")
            {
                CheckTickHighlight(ui, moved);
                ui.ClickText(Strings.Get("movement.analysis"));
                CheckTickHighlight(ui, moved);
            }
            ui.Key('Z', ctrl: true); Check(original.ContentEquals(ui.View.Document), "Slider DS undo lost source geometry");
            ui.ClickMap(target.TimeMs, target.X);
            ui.ClickMap(target.TimeMs, target.X);
            var xField = ui.View.XCoordinateFieldBounds!.Value;
            ui.Click(xField.X + 8, xField.Y + 8);
            ui.Key('A', ctrl: true); ui.Type((target.X + 5).ToString("0", System.Globalization.CultureInfo.InvariantCulture)); ui.Key(13);
            Check(!ui.View.IsEditingText, $"{imported}/{point} X edit was rejected");
            var xMoved = CatchStreamConverter.Convert(ui.View.Document).Objects.Single(o => o.SourceId == source && o.Kind == target.Kind && Math.Abs(o.TimeMs - target.TimeMs) < .001);
            Near(Math.Round(target.X + 5, 0, MidpointRounding.AwayFromZero), xMoved.X);
            ui.Key('Z', ctrl: true); Check(original.ContentEquals(ui.View.Document), "Slider X undo lost source geometry");
        }
    }

    public static void Labels()
    {
        var ui = new Ui(); ui.LoadDocument(Fruits()); ui.ClickText(Strings.Get("movement.analysis"));
        Check(ui.View.DistanceLabelBounds.Count > 0, "No DS labels on sparse connections");
        Check(ui.Canvas.Texts.Any(t => t.Value == Strings.Get("assist.ratio", 1)), "Green SV changed the base DS label");
        var bounds = ui.View.DistanceLabelBounds.ToArray();
        for (int i = 0; i < bounds.Length; i++)
        for (int j = i + 1; j < bounds.Length; j++)
            Check(bounds[i].Right < bounds[j].X || bounds[j].Right < bounds[i].X || bounds[i].Bottom < bounds[j].Y || bounds[j].Bottom < bounds[i].Y, "DS labels overlap");
        var longGap = Fruits(); longGap.Fruits.Clear();
        longGap.Fruits.AddRange([new Fruit { TimeMs = 1000, X = 100 }, new Fruit { TimeMs = 5000, X = 400 }]);
        ui.LoadDocument(longGap); ui.ClickText(Strings.Get("movement.analysis"));
        var labelBefore = ui.View.DistanceLabelBounds.Single();
        var plot = ui.View.CanvasPlotBounds;
        float panX = plot.X + 4, panY = plot.Y + 10;
        ui.View.PointerDown(panX, panY, 1, false, false);
        ui.View.PointerMove(panX, panY + (float)(2000 * ui.View.PixelsPerMs), false, false);
        ui.View.PointerUp(panX, panY + (float)(2000 * ui.View.PixelsPerMs), 1); ui.Paint();
        var labelAfter = ui.View.DistanceLabelBounds.Single();
        Near(labelBefore.X, labelAfter.X);
        Near(labelBefore.Y + 2000 * ui.View.PixelsPerMs, labelAfter.Y);
        var shortGap = Fruits(); shortGap.Fruits.Clear();
        shortGap.Fruits.AddRange([new Fruit { TimeMs = 100, X = 256 }, new Fruit { TimeMs = 175, X = 256 }]);
        ui.LoadDocument(shortGap); ui.ClickText(Strings.Get("movement.analysis"));
        plot = ui.View.CanvasPlotBounds;
        ui.View.Wheel(plot.X, plot.Bottom, 2400, false, false, true); ui.Paint();
        Check(ui.View.DistanceLabelBounds.Count == 1, "Short isolated connection was hidden at high zoom");
        shortGap.Fruits[1].TimeMs = 137.5;
        ui.LoadDocument(shortGap); ui.ClickText(Strings.Get("movement.analysis"));
        Check(ui.View.DistanceLabelBounds.Count == 0, "200 BPM eighth-beat interval was labelled");
        shortGap.Fruits[1].TimeMs = 138;
        ui.LoadDocument(shortGap); ui.ClickText(Strings.Get("movement.analysis"));
        Check(ui.View.DistanceLabelBounds.Count == 1, "Interval above the dense timing cutoff was hidden");
        var dense = Fruits(); dense.Fruits.Clear();
        for (int i = 0; i < 100; i++) dense.Fruits.Add(new Fruit { TimeMs = 1000 + i * 3, X = 256 });
        ui.LoadDocument(dense); ui.Paint();
        if (!ui.View.MovementAnalysisEnabled) ui.ClickText(Strings.Get("movement.analysis"));
        Check(ui.View.DistanceLabelBounds.Count < 99, "Dense connections did not suppress colliding labels");
        PlaybackLabelStability();
        FractionalLabelPrecision();
    }

    private static void FractionalLabelPrecision()
    {
        foreach (string language in new[] { "en", "zh-CN" })
        {
            Strings.SetLanguage(language);
            var map = Fruits(); map.Fruits.Clear(); map.DistancePerBeatOverride = 192;
            double interval = 60000.0 / 145 / 4;
            map.BeatLengthMs = 60000.0 / 145; map.TimingOffsetMs = 1000.2; map.TimingPoints.Clear();
            map.Fruits.AddRange([new Fruit { TimeMs = 1000.2, X = 256 },
                new Fruit { TimeMs = 1000.2 + interval, X = 96 },
                new Fruit { TimeMs = 1000.2 + interval * 2, X = 256 }]);
            var ui = new Ui(); ui.LoadDocument(map); ui.ClickText(Strings.Get("movement.analysis"));
            string expected = Strings.Get("assist.ratio", 10.0 / 3);
            Check(ui.Canvas.Texts.Count(t => t.Value == expected) == 2,
                "Connection labels rounded authored coordinates or timestamps before calculating DS");
            ui.ClickMap(map.Fruits[1].TimeMs, 96);
            Near(10.0 / 3, ui.View.DistanceReadout.Previous!.Value);
            Near(10.0 / 3, ui.View.DistanceReadout.Next!.Value);
            var original = ui.View.Document.DeepClone();
            Input(ui, false, "3.2");
            Check(ui.Canvas.Texts.Any(t => t.Value == Strings.Get("assist.ratio", 3.2)), "DS edit retained stale label spacing");
            ui.Key('Z', ctrl: true);
            Check(original.ContentEquals(ui.View.Document), "Label calculation changed undo content");
            Check(ui.Canvas.Texts.Count(t => t.Value == expected) == 2, "Undo retained stale label spacing");
            ui.View.ToggleOsuCanvas();
            ui.View.UpdateTransport(1000, 10000, true, false, false, null, null); ui.Paint();
            Check(ui.Canvas.Texts.Count(t => t.Value == expected) == 2,
                "Switching to osu lost authored precision in movement labels");
        }
        Strings.SetLanguage("en");
    }

    private static void PlaybackLabelStability()
    {
        var map = Fruits(); map.Fruits.Clear();
        for (int i = 0; i < 50; i++) map.Fruits.Add(new Fruit { TimeMs = 1000 + i * 40, X = 256 });
        var ui = new Ui(); ui.LoadDocument(map); ui.ClickText(Strings.Get("movement.analysis"));
        var events = ui.View.Conversion.Objects;
        var midpoints = events.Zip(events.Skip(1)).Select(p => (p.First.TimeMs + p.Second.TimeMs) / 2).ToArray();
        var visibility = new Dictionary<double, bool>();
        for (int frame = 0; frame < 100; frame++)
        {
            double start = 800 + frame * 13;
            double playhead = start + ui.View.CanvasPlotBounds.Height * .25 / ui.View.PixelsPerMs;
            ui.View.UpdateTransport(playhead, 10000, true, true, false, null, "fixture.wav"); ui.Paint();
            var plot = ui.View.CanvasPlotBounds;
            var visible = ui.View.DistanceLabelBounds.Select(r => ui.View.ViewStartMs + (plot.Bottom - r.Y - 9) / ui.View.PixelsPerMs).ToArray();
            foreach (double time in midpoints)
            {
                double y = plot.Bottom - (time - ui.View.ViewStartMs) * ui.View.PixelsPerMs;
                if (y < plot.Y + 30 || y > plot.Bottom - 30) continue;
                // Fractional midpoints are reconstructed from float screen coordinates.
                bool shown = visible.Any(t => Math.Abs(t - time) < .01);
                if (visibility.TryGetValue(time, out bool before)) Check(before == shown, $"DS label at {time} flickered during playback");
                visibility[time] = shown;
            }
        }
        Check(visibility.Values.Any(v => v) && visibility.Values.Any(v => !v), "Playback fixture did not exercise collision suppression");
    }

    private static void CheckTickHighlight(Ui ui, ConvertedCatchObject tick)
    {
        var rings = ui.Canvas.Circles.Where(c => !c.Filled && c.Color == 0xE7EBF2).ToArray();
        Check(rings.Length == 1, "Selected tick should have one distinct outer ring");
        Near(ui.View.PlayfieldBounds.X + tick.X / 512 * ui.View.PlayfieldBounds.Width, rings[0].X);
        Near(ui.View.CanvasPlotBounds.Bottom - (tick.TimeMs - ui.View.ViewStartMs) * ui.View.PixelsPerMs, rings[0].Y);
    }

    private static void Input(Ui ui, bool next, string value)
    {
        var field = (next ? ui.View.NextDistanceFieldBounds : ui.View.PreviousDistanceFieldBounds)!.Value;
        ui.Click(field.X + 8, field.Y + 8); ui.Key('A', ctrl: true); ui.Type(value); ui.Key(13);
    }
}
