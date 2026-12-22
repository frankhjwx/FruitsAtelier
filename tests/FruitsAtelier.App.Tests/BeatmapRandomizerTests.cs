using System.Diagnostics;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class BeatmapRandomizerTests
{
    private static readonly BeatmapRandomizerSettings Active = new()
    {
        Enabled = true, Strength = 80, Distribution = RandomizerDistribution.Binary, PreserveHyperdashes = false
    };

    public static void Run()
    {
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                Dock();
                EditPositions(false);
                EditPositions(true);
                Placement();
            }
        }
        finally { L.SetLanguage(language); }
    }

    private static Ui Open(BeatmapRandomizerSettings? settings = null)
    {
        var map = new MapDocument { DurationMs = 10000, BeatmapRandomizer = settings };
        map.Fruits.Add(new Fruit { TimeMs = 1000, X = 220, Y = 180 });
        map.Fruits.Add(new Fruit { TimeMs = 2000, X = 300, Y = 240 });
        var ui = new Ui(false);
        ui.LoadDocument(map);
        ui.Key('1');
        return ui;
    }

    private static void Dock()
    {
        var ui = Open();
        var snapshot = ui.View.Document.DeepClone();
        var first = snapshot.Fruits[0];
        ui.ClickFruit(first.Id);
        ui.ClickText(L.Get("ui.edit"));
        ui.ClickObjectAction(L.Get("beatmapRandomizer.title"));
        Click("enabled");
        Click("useSelection");
        Click("Binary");
        Click("preserve");
        Click("Individual");
        var strength = ui.Canvas.Texts.Last(t => t.Value == L.Get("song.RandomizeDropletStrength"));
        ui.Click(strength.X + 8 + (strength.MaxWidth - 16) * .8f, strength.Y + 31);
        var seed = ui.Canvas.Texts.Last(t => t.Value == L.Get("song.RandomizeDropletSeed"));
        ui.Click(seed.X + 20, seed.Y + 35);
        ui.Key('A', ctrl: true);
        ui.Type("2147483648"); ui.Paint();
        Check(ui.View.IsEditingText && ui.Canvas.Texts.Any(t => t.Value == L.Get("randomize.invalid")), "Invalid randomizer seed accepted.");
        ui.Key('A', ctrl: true);
        ui.View.PasteFieldText("-27"); ui.Key(13);
        WaitForPreview(ui);
        Check(!ui.View.IsDirty && ui.View.Document.ContentEquals(snapshot), "Preview mutated the project.");
        Check(Ghost(ui, first) && !Ghost(ui, snapshot.Fruits[1]), "Preview did not respect the selected parents.");
        ui.ClickObjectAction(L.Get("browser.cancel"));
        Check(!Ghost(ui, first) && !ui.View.IsDirty, "Cancel left the randomizer active.");
        Click("enabled");
        Click("useSelection");
        Click("Binary");
        Click("preserve");
        Click("Individual");
        Click("reroll");
        WaitForPreview(ui);
        ui.ClickObjectAction(L.Get("library.apply"));
        var applied = ui.View.Document.BeatmapRandomizer;
        Check(applied is { Active: true, Distribution: RandomizerDistribution.Binary, Seed: not 1337,
            PreserveHyperdashes: false, Sliders: RandomizerSliders.Individual, Targets.Length: 1 }
            && applied.Targets[0] == first.Id, "Apply lost a draft setting.");
        Check(ui.Fruit(first.Id).X == first.X && ui.View.IsDirty && Ghost(ui, first), "Apply changed authored positions.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.ContentEquals(snapshot) && !Ghost(ui, first), "Apply was not one undo transaction.");
        ui.Key('Y', ctrl: true);
        Check(ui.View.Document.BeatmapRandomizer == applied && Ghost(ui, first), "Redo did not restore the randomizer.");
        Click("enabled");
        Check(!Ghost(ui, first), "Turning off the effect did not preview the original.");
        ui.ClickObjectAction(L.Get("library.apply"));
        Check(ui.View.Document.BeatmapRandomizer == (applied! with { Enabled = false }) && !Ghost(ui, first),
            "Turning off the effect lost its settings.");
        Click("enabled");
        Click("Gaussian");
        ui.LoadDocument(snapshot);
        ui.Paint();
        Check(ui.View.Document.BeatmapRandomizer is null && !Ghost(ui, first), "Preview leaked into another document.");

        void Click(string suffix) => ui.ClickObjectAction(L.Get("beatmapRandomizer." + suffix));
    }

    private static void WaitForPreview(Ui ui)
    {
        var clock = Stopwatch.StartNew();
        do
        {
            ui.Paint();
            if (ui.Canvas.Texts.Any(t => t.Value == L.Get("beatmapRandomizer.constrained", 0))) return;
            Thread.Sleep(2);
        } while (clock.Elapsed.TotalSeconds < 5);
        throw new Exception("Preview did not settle: " + string.Join(", ", ui.Canvas.Texts.Where(t => t.X > 1020).Select(t => t.Value)));
    }

    private static bool Ghost(Ui ui, Fruit fruit)
    {
        var at = ui.ScreenAt(fruit.TimeMs, fruit.X);
        return ui.Canvas.Circles.Any(c => c.Filled && Math.Abs(c.Opacity - .30f) < .001f
            && Math.Abs(c.X - at.X) < .02 && Math.Abs(c.Y - at.Y) < .02);
    }

    private static void EditPositions(bool osu)
    {
        var ui = Open(Active);
        var original = ui.View.Document.DeepClone();
        var fruit = original.Fruits[0];
        double result = OsuBeatmapWriter.Serialize(original).PlayableObjects[0].X;
        Check(Math.Abs(result - fruit.X) == 80 && Ghost(ui, fruit), "Original fruit was not drawn at 30% opacity.");
        if (osu)
        {
            ui.View.ToggleOsuCanvas();
            ui.View.UpdateTransport(900, 10000, true, false, false, null, null);
            ui.Paint();
        }
        foreach (double x in new[] { fruit.X, result })
        {
            var p = Point(x);
            var to = Point(x + 32);
            ui.View.PointerDown(p.X, p.Y, 0, false, false); ui.Paint();
            Check(ui.View.SelectedObjectIds.Contains(fruit.Id), $"Cannot select object at {x} in osu={osu}.");
            ui.View.PointerMove(to.X, to.Y, false, false); ui.Paint();
            ui.View.PointerUp(to.X, to.Y, 0); ui.Paint();
            Check(Math.Abs(ui.Fruit(fruit.Id).X - fruit.X - 32) < 1.1,
                $"Drag at {x} edited {ui.Fruit(fruit.Id).X} instead of the original in osu={osu}.");
            double after = OsuBeatmapWriter.Serialize(ui.View.Document).PlayableObjects[0].X;
            Check(Math.Abs(after - result - 32) < 1.1, "Drag rerolled the fruit.");
            ui.Key('Z', ctrl: true);
            Check(ui.View.Document.ContentEquals(original), "Drag did not undo.");
        }

        (float X, float Y) Point(double x) => osu ? ui.View.OsuCanvasScreen(x, fruit.Y) : ui.ScreenAt(fruit.TimeMs, x);
    }

    private static void Placement()
    {
        var ui = Open(Active);
        ui.Key('2');
        ui.MoveMap(3000, 256);
        var target = ui.ScreenAt(3000, 256);
        var ghost = ui.Canvas.Circles.First(c => c.Filled && Math.Abs(c.Y - target.Y) < .3 && Math.Abs(c.Opacity - .6f) < .001);
        ui.ClickMap(3000, 256);
        var added = ui.View.Document.Fruits.Last();
        Check(Math.Abs(added.X - 256) < 1 && added.TimeMs == 3000, "Randomizer changed authored placement.");
        var result = OsuBeatmapWriter.Serialize(ui.View.Document).PlayableObjects.Single(o => o.SourceId == added.Id);
        Check(Math.Abs(ghost.X - ui.ScreenAt(result.TimeMs, result.X).X) < .1, "Placement disagreed with the export.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
