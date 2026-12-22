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
                if (!BeatmapRandomizer.IsAvailable)
                {
                    Unavailable();
                    Placement();
                    continue;
                }
                Dock();
                DifficultyChanges();
                SelectionEdges();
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

    private static void Unavailable()
    {
        var ui = Open(Active);
        var snapshot = ui.View.Document.DeepClone();
        var layout = ui.View.CaptureDockLayouts();
        layout.Mapping!.Right = new() { Panels = ["BeatmapRandomizer", "RandomizeDroplets"], Active = "BeatmapRandomizer" };
        layout.Timing!.Left = new() { Panels = ["BeatmapRandomizer"], Active = "BeatmapRandomizer" };
        ui.View.LibrarySettings.DockLayouts = layout;
        ui.View.RestoreDockLayouts();
        ui.View.ShowBeatmapRandomizer(); ui.Paint();
        var restored = ui.View.CaptureDockLayouts();
        Check(restored.Mapping!.Right!.Panels!.SequenceEqual(["RandomizeDroplets"])
            && restored.Mapping.Right.Active == "RandomizeDroplets" && restored.Timing!.Left!.Panels!.Length == 0,
            "An inactive panel returned through a saved layout.");
        foreach (string key in new[] { "ui.edit", "dock.layout" })
        {
            ui.ClickText(L.Get(key));
            Check(!ui.Canvas.Texts.Any(t => t.Value.Contains(L.Get("beatmapRandomizer.title")))
                && ui.Canvas.Texts.Any(t => t.Value.Contains(L.Get("randomize.title"))), "Incorrect randomizer menu entries.");
            ui.Key(27);
        }
        var fruit = snapshot.Fruits[0];
        ui.ClickFruit(fruit.Id);
        Check(!Origin(ui, fruit) && ui.View.SelectedObjectIds.Contains(fruit.Id)
            && !ui.View.IsDirty && ui.View.Document.ContentEquals(snapshot), "Stored settings changed the canvas or content.");
    }

    private static void Dock()
    {
        var ui = Open();
        var snapshot = ui.View.Document.DeepClone();
        var first = snapshot.Fruits[0];
        ui.ClickFruit(first.Id);
        ui.ClickText(L.Get("ui.edit"));
        ui.ClickObjectAction(L.Get("beatmapRandomizer.title"));
        Check(!ui.Canvas.Texts.Any(t => t.Value == L.Get("library.apply") || t.Value == L.Get("browser.cancel")),
            "The dock should take effect directly.");
        Click("enabled");
        Check(ui.View.IsDirty && ui.View.Document.BeatmapRandomizer is { Enabled: true }, "Toggle did not apply immediately.");
        Click("useSelection");
        Click("Binary");
        Click("preserve");
        Click("Individual");
        var strength = ui.Canvas.Texts.Last(t => t.Value == L.Get("song.RandomizeDropletStrength"));
        float X(float fraction) => strength.X + 8 + (strength.MaxWidth - 16) * fraction;
        float y = strength.Y + 31;
        ui.View.PointerDown(X(.3f), y, 0, false, false); ui.Paint();
        ui.View.PointerMove(X(.6f), y, false, false); ui.Paint();
        Check(ui.View.Document.BeatmapRandomizer!.Strength == 60, "Strength did not follow pointer movement.");
        ui.View.PointerUp(X(.8f), y, 0); ui.Paint();
        Check(ui.View.Document.BeatmapRandomizer!.Strength == 80, "Release missed the final strength.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.BeatmapRandomizer is { Strength: 20, Sliders: RandomizerSliders.Individual },
            "One drag should produce one undo step.");
        ui.Key('Y', ctrl: true);
        ui.View.PointerDown(X(.4f), y, 0, false, false); ui.Paint();
        ui.View.CancelInteraction(); ui.Paint();
        Check(ui.View.Document.BeatmapRandomizer!.Strength == 80, "Interrupted drag changed the previous strength.");
        ui.View.PointerDown(X(.2f), y, 0, false, false); ui.Paint();
        ui.Key(27);
        Check(!ui.View.LibraryVisible && !ui.View.DiscardConfirmationVisible && !ui.View.WantsCapture && ui.View.Document.BeatmapRandomizer!.Strength == 80,
            "Esc must cancel an in-progress strength drag without leaving the map.");
        var seed = ui.Canvas.Texts.Last(t => t.Value == L.Get("song.RandomizeDropletSeed"));
        ui.Click(seed.X + 20, seed.Y + 35);
        ui.Key('A', ctrl: true);
        ui.View.PasteFieldText("2147483648"); ui.Paint();
        Check(ui.View.IsEditingText && ui.Canvas.Texts.Any(t => t.Value == L.Get("randomize.invalid"))
            && ui.View.Document.BeatmapRandomizer!.Seed == 1337, "Invalid randomizer seed accepted.");
        ui.Key('A', ctrl: true);
        ui.View.PasteFieldText("-27"); ui.Paint();
        Check(ui.View.Document.BeatmapRandomizer!.Seed == -27, "Seed required an extra confirmation.");
        ui.Key(13);
        WaitForOutput(ui);
        Check(Origin(ui, first) && !Origin(ui, snapshot.Fruits[1]), "Effect did not respect selected parents.");
        Click("reroll");
        var applied = ui.View.Document.BeatmapRandomizer;
        Check(applied is { Active: true, Distribution: RandomizerDistribution.Binary, Seed: not -27, Strength: 80,
            PreserveHyperdashes: false, Sliders: RandomizerSliders.Individual, Targets.Length: 1 }
            && applied.Targets[0] == first.Id, "Reroll lost another setting.");
        WaitForOutput(ui);
        Check(ui.Fruit(first.Id).X == first.X && ui.View.IsDirty && Origin(ui, first), "Randomizing changed authored positions.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.BeatmapRandomizer == (applied! with { Seed = -27 }), "Reroll did not undo separately.");
        ui.Key('Y', ctrl: true);
        Check(ui.View.Document.BeatmapRandomizer == applied && Origin(ui, first), "Redo did not restore the randomizer.");
        Click("enabled"); WaitForOutput(ui);
        Check(ui.View.Document.BeatmapRandomizer == (applied! with { Enabled = false }) && !Origin(ui, first),
            "Turning off the effect lost its settings.");
        Click("enabled");
        Click("Gaussian");
        ui.LoadDocument(snapshot);
        ui.Paint();
        Check(ui.View.Document.BeatmapRandomizer is null && !Origin(ui, first), "Output leaked into another document.");

        void Click(string suffix) => ui.ClickObjectAction(L.Get("beatmapRandomizer." + suffix));
    }

    private static void DifficultyChanges()
    {
        var first = new MapDocument { DurationMs = 10000, Fruits = { new() { TimeMs = 1000, X = 220 } } };
        var second = first.DeepClone();
        second.BeatmapRandomizer = Active with { Seed = 925 };
        var project = BeatmapProject.FromDocuments([first, second]);
        var ui = new Ui(false);
        ui.View.LoadProject(project, project.Difficulties[0].Id);
        ui.View.ShowBeatmapRandomizer(); ui.Paint();
        var slider = ui.Canvas.Texts.Last(t => t.Value == L.Get("song.RandomizeDropletStrength"));
        float X(float fraction) => slider.X + 8 + (slider.MaxWidth - 16) * fraction;
        float y = slider.Y + 31;
        ui.View.PointerDown(X(.4f), y, 0, false, false); ui.Paint();
        ui.View.PointerUp(X(.2f), y, 0); ui.Paint();
        Check(!ui.View.IsDirty && ui.View.Document.BeatmapRandomizer is null, "Returning to default strength edited an untouched difficulty.");
        ui.ClickObjectAction(L.Get("beatmapRandomizer.enabled"));
        ui.ClickObjectAction(L.Get("beatmapRandomizer.Laplace"));
        Check(ui.View.SwitchDifficulty(1), "Could not switch with conversion pending.");
        WaitForOutput(ui);
        Check(ui.View.Document.BeatmapRandomizer == second.BeatmapRandomizer && Origin(ui, second.Fruits[0]), "Sibling used the previous effect.");
        ui.ClickObjectAction(L.Get("beatmapRandomizer.enabled"));
        Check(ui.View.SwitchDifficulty(0), "Could not switch back to the edited difficulty.");
        WaitForOutput(ui);
        Check(ui.View.Document.BeatmapRandomizer is { Enabled: true, Distribution: RandomizerDistribution.Laplace },
            "Switching difficulties lost the active settings.");
        ui.Key('Z', ctrl: true);
        Check(ui.View.Document.BeatmapRandomizer is { Enabled: true, Distribution: RandomizerDistribution.Gaussian },
            "Undo included a sibling's changes.");
    }

    private static void SelectionEdges()
    {
        foreach (bool original in new[] { false, true })
        foreach (int direction in new[] { -1, 1 })
        {
            var ui = Open(Active);
            var fruit = ui.View.Document.Fruits[0];
            double playable = OsuBeatmapWriter.Serialize(ui.View.Document).PlayableObjects[0].X;
            var p = ui.ScreenAt(fruit.TimeMs, original ? fruit.X : playable);
            float x = p.X + direction * 30;
            ui.View.PointerDown(x, p.Y + direction * 90, 0, false, false); ui.Paint();
            ui.View.PointerMove(p.X, p.Y, false, false); ui.Paint();
            ui.View.PointerUp(p.X, p.Y, 0); ui.Paint();
            Check(ui.View.SelectedObjectIds.SequenceEqual([fruit.Id]) && !ui.View.IsDirty,
                $"Marquee missed the centre on an edge (original={original}, direction={direction}).");
        }
    }

    private static void WaitForOutput(Ui ui)
    {
        var clock = Stopwatch.StartNew();
        do
        {
            ui.Paint();
            if (!ui.View.ConversionRefreshing) return;
            Thread.Sleep(2);
        } while (clock.Elapsed.TotalSeconds < 5);
        throw new Exception("Randomizer did not settle: " + string.Join(", ", ui.Canvas.Texts.Where(t => t.X > 1020).Select(t => t.Value)));
    }

    private static bool Origin(Ui ui, Fruit fruit)
    {
        var at = ui.ScreenAt(fruit.TimeMs, fruit.X);
        return ui.Canvas.Circles.Any(c => !c.Filled && c.Radius == 3.5f
            && Math.Abs(c.X - at.X) < .02 && Math.Abs(c.Y - at.Y) < .02);
    }

    private static void EditPositions(bool osu)
    {
        var ui = Open(Active);
        var original = ui.View.Document.DeepClone();
        var fruit = original.Fruits[0];
        double result = OsuBeatmapWriter.Serialize(original).PlayableObjects[0].X;
        Check(Math.Abs(result - fruit.X) == 80 && Origin(ui, fruit), "Missing original position marker.");
        if (osu)
        {
            ui.View.ToggleOsuCanvas();
            ui.View.UpdateTransport(900, 10000, true, false, false, null, null);
            ui.Paint();
        }
        var origin = Point(fruit.X);
        var target = Point(result);
        bool Connected() => ui.Canvas.Lines.Any(l => l.Width == 1 && Math.Abs(l.X2 - target.X) < .02
            && Math.Abs(l.Y2 - target.Y) < .02 && Math.Abs(l.X1 - origin.X) < 5 && Math.Abs(l.Y1 - origin.Y) < .02);
        Check(ui.Canvas.Circles.Any(c => !c.Filled && c.Radius == 3.5f && Math.Abs(c.X - origin.X) < .02
            && Math.Abs(c.Y - origin.Y) < .02) && !Connected(), "Idle original position should have a ring only.");
        ui.View.PointerMove(origin.X, origin.Y, false, false); ui.Paint();
        Check(Connected(), "Hover should link the original and playable positions.");
        ui.View.PointerMove(0, 0, false, false); ui.Paint();
        Check(!Connected(), "Hover link survived pointer exit.");
        foreach (double x in new[] { fruit.X, result })
        {
            var p = Point(x);
            var to = Point(x + 32);
            ui.View.PointerDown(p.X, p.Y, 0, false, false); ui.Paint();
            Check(ui.View.SelectedObjectIds.Contains(fruit.Id), $"Cannot select object at {x} in osu={osu}.");
            Check(Connected(), "Selection lost the link to the playable position.");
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
