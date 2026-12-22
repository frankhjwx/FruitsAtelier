using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class PrecisionIndicatorTests
{
    public static void Run()
    {
        string original = L.Language;
        try
        {
            foreach (string language in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(language);
                Selection(false);
                Selection(true);
                Placement();
                NarrowWindow();
                Randomized();
            }
        }
        finally { L.SetLanguage(original); }
    }

    private static MapDocument Pattern()
    {
        var map = new MapDocument { BeatLengthMs = 440, DurationMs = 10000 };
        foreach (int x in new[] { 100, 200, 350, 100, 260, 70, 255, 10, 120 })
        {
            int i = map.Fruits.Count;
            map.Fruits.Add(new() { Id = new Guid(i + 1, 1, 0, new byte[8]), X = x, Y = 80 + i * 36, TimeMs = 1000 + i * 110 });
        }
        return map;
    }

    private static void Selection(bool osu)
    {
        var map = Pattern();
        var ui = new Ui(false); ui.LoadDocument(map); ui.Key('1');
        if (osu) ui.View.ToggleOsuCanvas();
        ui.View.UpdateTransport(1100, 10000, true, false, false, null, null); ui.Paint();
        Select(2);
        var before = ui.View.MovementReadout;
        var distance = ui.View.DistanceReadout;
        Check(!ui.View.CaptureDockLayouts().Mapping!.ShowPrecision && Has(ui, L.Get("movement.precision")), "Precision must be optional.");
        Switch(ui);
        Check(Has(ui, L.Get("movement.milliseconds", 38.9188374)) && Has(ui, "00:01:220"), "Wrong note or correction in indicator.");
        Check(Has(ui, L.Get("movement.standard")) && ui.View.MovementReadout == before && ui.View.DistanceReadout == distance,
            "Changing display mode altered movement or DS.");
        var saved = ui.View.CaptureDockLayouts();
        Check(saved.Mapping!.ShowPrecision && !ui.View.IsEditingText && !ui.View.WantsCapture, "Display toggle entered a numeric field.");
        var restored = new Ui(false); restored.View.LibrarySettings.DockLayouts = saved; restored.View.RestoreDockLayouts();
        restored.LoadDocument(map); restored.Key('1'); restored.ClickFruit(map.Fruits[2].Id);
        Check(Has(restored, L.Get("movement.milliseconds", 38.9188374)), "Saved display preference did not survive a layout restore.");
        Select(3);
        Check(Has(ui, L.Get("movement.milliseconds", 38.7333117)) && Has(ui, "00:01:330"), "Selection retained the previous note.");
        Select(8);
        Check(Has(ui, "—") && Has(ui, "00:01:880"), "The final note has no future context.");
        Switch(ui);
        Check(Has(ui, L.Get("movement.precision")) && !ui.View.CaptureDockLayouts().Mapping!.ShowPrecision,
            "Could not return to the movement display.");
        Check(ui.View.Document.ContentEquals(map) && !ui.View.IsDirty, "Reading precision changed authored content.");

        void Select(int index)
        {
            var fruit = map.Fruits[index];
            if (osu)
            {
                ui.View.UpdateTransport(fruit.TimeMs, 10000, true, false, false, null, null); ui.Paint();
                var p = ui.View.OsuCanvasScreen(fruit.X, fruit.Y);
                ui.Click(p.X, p.Y);
            }
            else ui.ClickFruit(fruit.Id);
        }
    }

    private static void Placement()
    {
        var map = Pattern();
        map.TimingPoints.Add(new() { TimeMs = 1000, BeatLengthMs = 440 });
        map.Fruits.RemoveRange(3, map.Fruits.Count - 3);
        var ui = new Ui(false); ui.LoadDocument(map); ui.Key('1'); ui.ClickFruit(map.Fruits[^1].Id);
        Switch(ui);
        Check(Has(ui, "—"), "No result expected ahead of the next arrival.");
        ui.Key('2'); ui.MoveMap(1330, 100);
        Check(Has(ui, "00:01:220") && Has(ui, L.Get("movement.milliseconds", 38.9188374)), "Placement must evaluate the previous event. " +
            string.Join(", ", ui.Canvas.Texts.Where(t => ui.View.MovementOverlayBounds?.Contains(t.X, t.Y) == true).Select(t => t.Value)));
        ui.MoveMap(1330, 450);
        Check(!Has(ui, L.Get("movement.milliseconds", 38.9188374)), "Moving the candidate left a stale value.");
        Check(!ui.View.IsDirty && ui.View.Document.ContentEquals(map), "Placement preview changed the map.");
        ui.ClickMap(1330, 100);
        ui.Key('1'); ui.ClickFruit(map.Fruits[2].Id);
        Check(ui.View.Document.Fruits[^1].TimeMs == 1330 && Has(ui, L.Get("movement.milliseconds", 38.9188374)),
            "Placed arrival changed the precision of the preceding note.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.ContentEquals(map), "Mode switch added an undo step.");
    }

    private static void NarrowWindow()
    {
        var map = Pattern();
        var ui = new Ui(false); ui.Resize(980, 620); ui.LoadDocument(map);
        ui.View.ShowBeatmapRandomizer(); ui.View.ToggleOsuCanvas();
        ui.View.UpdateTransport(1220, 10000, true, false, false, null, null);
        ui.Key('1');
        var selected = ui.View.OsuCanvasScreen(350, 152);
        ui.Click(selected.X, selected.Y);
        var mode = ui.View.MovementModeBounds ?? throw new Exception("Missing mode on narrow canvas.");
        var media = ui.View.LibrarySettings.EnableVideoStoryboard;
        ui.View.PointerMove(mode.X + 8, mode.Y + 8, false, false); ui.Paint();
        ui.Click(mode.X + 8, mode.Y + 8);
        Check(ui.View.LibrarySettings.EnableVideoStoryboard == media && Has(ui, L.Get("movement.milliseconds", 38.9188374)),
            "Background controls intercepted the mode switch on a narrow canvas.");
    }

    private static void Randomized()
    {
        var map = Pattern();
        map.BeatmapRandomizer = new() { Enabled = true, Strength = 75, Distribution = RandomizerDistribution.Binary, PreserveHyperdashes = false };
        var export = OsuBeatmapWriter.Serialize(map);
        var output = export.PlayableObjects;
        var values = CatchNotePrecision.Calculate(output, map.CircleSize);
        var original = CatchNotePrecision.Calculate(export.BeforeRandomization!.PlayableObjects, map.CircleSize);
        int i = Enumerable.Range(2, output.Count - 3).First(n => values[n] is > 0 and < double.PositiveInfinity && values[n] != original[n]);
        var ui = new Ui(false); ui.LoadDocument(map); ui.Key('1'); ui.ClickFruit(map.Fruits[i].Id);
        Switch(ui);
        Check(Has(ui, L.Get("movement.milliseconds", values[i]!.Value)), "Precision ignored the randomized playable position.");
    }

    private static bool Has(Ui ui, string text)
        => ui.View.MovementOverlayBounds is { } panel && ui.Canvas.Texts.Any(t => t.Value == text && panel.Contains(t.X, t.Y));

    private static void Switch(Ui ui)
    {
        var bounds = ui.View.MovementModeBounds ?? throw new Exception("Movement mode switch missing.");
        ui.Click(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
