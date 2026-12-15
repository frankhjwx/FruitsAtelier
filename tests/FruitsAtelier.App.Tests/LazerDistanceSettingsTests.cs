using System.Reflection;
using FruitsAtelier.App.Editor;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class LazerDistanceSettingsTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    public static void Run()
    {
        string language = L.Language;
        string root = Path.GetFullPath(Path.Combine("artifacts/tests/lazer-distance-settings", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        try
        {
            var sanitized = new LibrarySettings { LazerDistanceCustomSpeeds = new[] { -1d, 0, .5, 1, 1.25, 1.25, 3, 4, double.NaN } };
            Check(sanitized.LazerDistanceCustomSpeeds.SequenceEqual([1.25, 3d]), "Custom preferences must reject invalid, duplicate and fixed speeds.");
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var ui = new Ui(false);
                ui.View.LibrarySettings.LazerEditing = true;
                ui.View.LibrarySettings.Workspace = Path.Combine(root, locale);
                ui.View.LibrarySettings.OsuRoot = "";
                int saves = 0;
                var map = new MapDocument { DurationMs = 4000, IsDemo = false, BeatLengthMs = 500, CircleSize = 5 };
                map.DistanceSnapRatios.AddRange([.75, 1.5]);
                ui.LoadDocument(map); ui.SetSnapDivisor(8);
                ui.View.RequestViewPreference = () => { saves++; ui.View.LibrarySettings.Save(path); };
                var before = ui.View.Document.DeepClone();
                bool dirty = ui.View.IsDirty;
                var cached = ui.View.LazerDistanceSpeeds;
                Check(cached.SequenceEqual([.5, 1d]) && ReferenceEquals(cached, ui.View.LazerDistanceSpeeds), "Speed reads must reuse the fixed-guide snapshot.");
                ui.View.OpenDistanceSnapDialog(); ui.Paint();
                Check((int)typeof(EditorView).GetField("dsSnap", Private)!.GetValue(ui.View)! == 4,
                    "Lazer configuration defaults to quarter-beat preview independently of editor snap.");
                Check(ui.View.LibrarySettings.LazerDistanceGuidesVisible, "DS guide visibility defaults to on.");
                ui.ClickText(L.Get("ds.showGuides"));
                ui.ClickText(L.Get("mac.cancel"));
                Check(ui.View.LibrarySettings.LazerDistanceGuidesVisible, "Cancel preserves guide visibility.");
                ui.View.OpenDistanceSnapDialog(); ui.Paint();
                var track = ui.View.DistanceSnapTrackBounds;
                var preview = ui.View.DistanceSnapPreviewBounds;
                Check(ui.View.DistanceSnapPointerBounds.Count == 2 && ui.View.DistanceSnapBaseTrackBounds.Y < track.Y
                    && preview.X > track.Right && preview.Height > 0, "Lazer must reuse the SV, segmented preset and interactive preview layout.");
                foreach (string key in new[] { "ds.baseTitle", "movement.stand", "movement.walk", "movement.dash", "movement.hyperdash" })
                    Check(ui.Canvas.Texts.Any(text => text.Value == L.Get(key)), "Shared DS layout is missing " + key);
                double[] limits = Limits();
                var oracle = HyperDashCalculator.Evaluate(0, 0, 125, 512, HyperDashCalculator.CreateContext(map.CircleSize)).State.Movement!.Value;
                Check(Math.Abs(limits[1] - oracle.StandLimit / 125) < .000001 && Math.Abs(limits[2] - oracle.WalkLimit / 125) < .000001
                    && Math.Abs(limits[3] - oracle.DashLimit / 125) < .000001, "Speed bands must use the current map's actual movement thresholds.");
                foreach (var fixedArrow in ui.View.DistanceSnapPointerBounds.ToArray())
                    RightClick(fixedArrow.X + 8, fixedArrow.Y + 8);
                Check(ui.View.DistanceSnapPointerBounds.Count == 2, "Fixed guide arrows cannot be removed.");
                var fixedPointer = ui.View.DistanceSnapPointerBounds[0];
                ui.View.PointerDown(fixedPointer.X + 8, fixedPointer.Y + 8, 0, false, false);
                ui.View.PointerMove(track.Right, track.Y + 8, false, false); ui.View.PointerUp(track.Right, track.Y + 8, 0); ui.Paint();
                Check(ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.lazerValue", .5) && text.Bold), "Fixed guide arrows cannot be moved.");
                ui.ClickText(L.Get("ds.add"));
                Check(ui.View.DistanceSnapPointerBounds.Count == 3 && ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1d]), "Add must create a local custom speed draft.");
                Drag(1.25, cancel: true);
                Check(ui.View.DistanceSnapDialogVisible && ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.lazerValue", .1)), "Escape must restore a custom speed before dragging.");
                ui.ClickText(L.Get("mac.cancel"));
                Check(ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1d]) && saves == 0, "Cancel must discard custom speed changes.");
                ui.View.OpenDistanceSnapDialog(); ui.Paint(); ui.ClickText(L.Get("ds.add")); Drag(1.25);
                ui.ClickText(L.Get("ds.showValues"));
                ui.Click(X(200), Y(0)); ui.Click(X(265), Y(.25));
                ui.View.PointerMove(preview.X - 10, preview.Y, false, false); ui.Paint();
                Check(ui.View.DistanceSnapPreviewFruits.Count == 2
                    && Math.Abs(ui.View.DistanceSnapPreviewFruits[1].X - 262.5) < .001
                    && ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.lazerSpeed", .5)), "Shared preview must snap and label using px/ms speeds independently of base SV.");
                ui.ClickText(L.Get("library.apply"));
                Check(saves == 1 && ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1, 1.25]), "Apply must save global custom speeds.");
                Check(!ReferenceEquals(cached, ui.View.LazerDistanceSpeeds) && LibrarySettings.Load(path).LazerDistanceCustomSpeeds.SequenceEqual([1.25]), "Speed cache must refresh and preferences must survive restart.");
                Check(before.ContentEquals(ui.View.Document) && dirty == ui.View.IsDirty, "Speed-only configuration must preserve map content and dirty state.");
                ui.LoadDocument(new MapDocument { DurationMs = 3000, IsDemo = false });
                Check(ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1, 1.25]), "Speeds must apply globally across maps.");
                ui.LoadDocument(map);
                ui.View.OpenDistanceSnapDialog(); ui.Paint();
                var field = ui.View.DistanceSnapBaseFieldBounds;
                ui.Click(field.X + 10, field.Y + 10); ui.Key('A', ctrl: true); ui.View.PasteFieldText("200"); ui.Paint();
                ui.ClickText(L.Get("ds.dsPresets"));
                Check(ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.ratio", .72))
                    && ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.ratio", 1.44)),
                    "Editing base SV with Speed presets selected must also rescale the coexisting DS draft.");
                ui.ClickText(L.Get("ds.speedPresets"));
                Check(before.ContentEquals(ui.View.Document) && ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1, 1.25]),
                    "Base SV and coexisting preset drafts must remain uncommitted before Apply.");
                ui.ClickText(L.Get("library.apply")); WaitBase(ui);
                Check(ui.View.Document.DistancePerBeat == 200 && ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1, 1.25])
                    && ui.View.Document.DistanceSnapRatios.SequenceEqual([.72, 1.44]), "Base SV edits must preserve custom speeds and commit the rescaled DS draft.");
                ui.Key('Z', ctrl: true);
                Check(before.ContentEquals(ui.View.Document) && ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1, 1.25]), "Base SV undo must preserve global speed preferences.");
                ui.View.OpenSettings(); ui.Paint(); ui.View.ApplySettings(path); ui.Paint(); ui.Key(27);
                Check(ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1, 1.25]), "Unrelated settings must preserve global speeds.");
                ui.View.OpenDistanceSnapDialog(); ui.Paint(); ui.ClickText(L.Get("ds.showGuides"));
                ui.ClickText(L.Get("library.apply"));
                Check(!ui.View.LibrarySettings.LazerDistanceGuidesVisible && !LibrarySettings.Load(path).LazerDistanceGuidesVisible,
                    "Guide visibility persists globally.");
                ui.View.OpenSettings(); ui.Paint(); ui.View.ApplySettings(path); ui.Paint(); ui.Key(27);
                Check(!ui.View.LibrarySettings.LazerDistanceGuidesVisible, "Unrelated settings preserve hidden guides.");
                ui.View.OpenDistanceSnapDialog(); ui.Paint();
                var arrow = ui.View.DistanceSnapPointerBounds[2]; RightClick(arrow.X + 8, arrow.Y + 8);
                ui.ClickText(L.Get("library.apply"));
                Check(ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1d]), "Removing a custom arrow must retain fixed guides.");
                ui.View.LibrarySettings.LazerEditing = false;
                ui.View.OpenDistanceSnapDialog(); ui.Paint();
                Check(ui.View.DistanceSnapPointerBounds.Count == 2 && ui.View.Document.DistanceSnapRatios.SequenceEqual([.75, 1.5]), "Mapping DS presets remain independent.");
                ui.Key(27);
                ui.Resize(980, 620);
                ui.View.LibrarySettings.LazerEditing = true;
                double[] crowded = [.01, .11, .21, .31, 1.23, 1.99, 2.22, 2.99];
                ui.View.LibrarySettings.LazerDistanceCustomSpeeds = crowded;
                ui.View.OpenDistanceSnapDialog(); ui.Paint();
                Check(ui.View.DistanceSnapPointerBounds.Count == 10, "Compact shared dialog must retain all eight custom and two fixed arrows.");
                var badgeRows = ui.Canvas.Texts.Where(text => text.Y > ui.View.DistanceSnapTrackBounds.Bottom && text.Y < ui.View.FlowSnapToggleBounds.Y
                    && ui.Canvas.Outlines.Any(o => o.Bounds.Contains(text.X, text.Y) && o.Bounds.Y > ui.View.DistanceSnapTrackBounds.Bottom)
                    && crowded.Concat([.5, 1d]).Any(speed => text.Value == L.Get("ds.lazerValue", speed))).ToArray();
                Check(badgeRows.Length == 10 && badgeRows.Select(text => text.Y).Distinct().Count() == 1,
                    "All speed badges must fit one row at 980 by 620 without pushing lower controls beyond the dialog.");
                ui.Key(27);

                float X(double x) => preview.X + 10 + (float)(x / 512) * (preview.Width - 20);
                float Y(double beat) => preview.Bottom - 12 - (float)(beat / 4) * (preview.Height - 24);
                double[] Limits() => (double[])typeof(EditorView).GetMethod("LazerDistanceSnapLimits", Private)!.Invoke(ui.View, null)!;
                void RightClick(float x, float y)
                { ui.View.PointerDown(x, y, 2, false, false); ui.View.PointerUp(x, y, 2); ui.Paint(); }
                void Drag(double speed, bool cancel = false)
                {
                    var pointer = ui.View.DistanceSnapPointerBounds[2];
                    float fraction = (float)typeof(EditorView).GetMethod("DistanceSnapFraction", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [speed, Limits()])!;
                    float x = track.X + fraction * track.Width;
                    ui.View.PointerDown(pointer.X + 8, pointer.Y + 8, 0, false, false);
                    ui.View.PointerMove(x, track.Y + 8, true, false);
                    if (cancel) ui.Key(27);
                    ui.View.PointerUp(x, track.Y + 8, 0); ui.Paint();
                }
            }
        }
        finally { L.SetLanguage(language); }
        PresetModes(root);
        CollinearInBothModes();
    }

    private static void PresetModes(string root)
    {
        const string DsKey = "ds.dsPresets", SpeedKey = "ds.speedPresets";
        foreach (bool lazer in new[] { false, true })
        {
            var ui = new Ui(false);
            ui.View.LibrarySettings.LazerEditing = lazer;
            ui.View.LibrarySettings.Workspace = Path.Combine(root, "modes-" + lazer);
            ui.View.LibrarySettings.OsuRoot = "";
            string path = Path.Combine(root, "modes-" + lazer + ".json");
            ui.View.RequestViewPreference = () => ui.View.LibrarySettings.Save(path);
            var map = new MapDocument { DurationMs = 4000, IsDemo = false };
            map.DistanceSnapRatios.AddRange([1.3, .9, 1.3]);
            ui.LoadDocument(map);
            var before = ui.View.Document.DeepClone();
            bool dirty = ui.View.IsDirty;
            Check(ui.View.UsesSpeedDistanceSnap == lazer, "Mapping must default to DS and lazer to Speed presets.");
            ui.View.OpenDistanceSnapDialog(); ui.Paint();
            Check((bool)typeof(EditorView).GetField("dsSpeedMode", Private)!.GetValue(ui.View)! == lazer,
                "The dialog must restore the current editor's selected preset mode.");
            Check(ui.View.DistanceSnapDsModeBounds.Y == ui.View.DistanceSnapSpeedModeBounds.Y,
                "DS and Speed preset selectors must share one row.");
            ui.ClickText(L.Get(DsKey)); ui.ClickText(L.Get("ds.add"));
            Check(ui.View.DistanceSnapPointerBounds.Count == 4, "DS draft must allow its existing preset edits.");
            ui.ClickText(L.Get(SpeedKey)); ui.ClickText(L.Get("ds.add"));
            Check(ui.View.DistanceSnapPointerBounds.Count == 3, "Speed draft must allow a separate custom preset.");
            bool objectBefore = (bool)typeof(EditorView).GetField("dsObjectSnap", Private)!.GetValue(ui.View)!;
            Click(ui.View.ObjectSnapToggleBounds);
            Check((bool)typeof(EditorView).GetField("dsObjectSnap", Private)!.GetValue(ui.View)! == objectBefore,
                "Object snap configuration must be inactive in Speed mode.");
            ui.ClickText(L.Get(DsKey));
            Check(ui.View.DistanceSnapPointerBounds.Count == 4, "Switching tabs must preserve the DS draft.");
            Click(ui.View.ObjectSnapToggleBounds);
            Check((bool)typeof(EditorView).GetField("dsObjectSnap", Private)!.GetValue(ui.View)! != objectBefore,
                "DS mode must support object snap configuration in either editing mode.");
            ui.ClickText(L.Get(SpeedKey));
            Check(ui.View.DistanceSnapPointerBounds.Count == 3 && ui.View.UsesSpeedDistanceSnap == lazer,
                "Switching tabs must preserve the Speed draft and leave the applied mode unchanged.");
            ui.ClickText(L.Get("mac.cancel"));
            Check(before.ContentEquals(ui.View.Document) && ui.View.LazerDistanceSpeeds.SequenceEqual([.5, 1d])
                && ui.View.UsesSpeedDistanceSnap == lazer, "Cancel must discard both drafts and mode selection.");
            ui.View.OpenDistanceSnapDialog(); ui.Paint();
            ui.ClickText(L.Get(lazer ? DsKey : SpeedKey)); ui.ClickText(L.Get("library.apply"));
            Check(ui.View.UsesSpeedDistanceSnap != lazer && before.ContentEquals(ui.View.Document) && ui.View.IsDirty == dirty,
                "Applying only a mode selection must preserve exact map presets and dirty state.");
            var restored = LibrarySettings.Load(path);
            Check(restored.MappingSpeedDistanceSnap == !lazer && restored.LazerSpeedDistanceSnap == !lazer,
                "The current editor's mode selection must persist independently.");
            ui.LoadDocument(new MapDocument { DurationMs = 2000, IsDemo = false });
            Check(ui.View.UsesSpeedDistanceSnap != lazer, "Mode selection must be global across maps.");
            ui.LoadDocument(map);
            ui.View.OpenDistanceSnapDialog(); ui.Paint();
            ui.ClickText(L.Get(DsKey)); ui.ClickText(L.Get("ds.add"));
            ui.ClickText(L.Get(SpeedKey)); ui.ClickText(L.Get("ds.add"));
            ui.ClickText(L.Get("library.apply"));
            Check(ui.View.Document.DistanceSnapRatios.SequenceEqual([0, .9, 1.3, 1.3]) && ui.View.IsDirty
                && ui.View.LibrarySettings.LazerDistanceCustomSpeeds.SequenceEqual([.1]),
                "Apply must commit both edited drafts, with map DS content and global speed preferences.");
            ui.Key('Z', ctrl: true);
            Check(before.ContentEquals(ui.View.Document) && ui.View.UsesSpeedDistanceSnap
                && ui.View.LibrarySettings.LazerDistanceCustomSpeeds.SequenceEqual([.1]),
                "Undo must restore edited map DS while retaining global speed preferences and mode selection.");
            ui.View.OpenSettings(); ui.Paint(); ui.View.ApplySettings(path); ui.Paint(); ui.Key(27);
            Check(ui.View.UsesSpeedDistanceSnap && ui.View.LibrarySettings.MappingSpeedDistanceSnap == !lazer
                && ui.View.LibrarySettings.LazerSpeedDistanceSnap,
                "General settings Apply must preserve both editor mode preferences.");

            void Click(FruitsAtelier.App.Rendering.Rect bounds) => ui.Click(bounds.X + 8, bounds.Y + 8);
        }
    }

    private static void CollinearInBothModes()
    {
        foreach (bool speed in new[] { false, true })
        {
            var ui = new Ui(false);
            ui.View.LibrarySettings.LazerEditing = true;
            ui.View.LibrarySettings.LazerSpeedDistanceSnap = speed;
            var map = new MapDocument { DurationMs = 4000, IsDemo = false, BeatLengthMs = 500, DistanceSnapCollinear = true };
            map.DistanceSnapRatios.Add(1);
            ui.LoadDocument(map); ui.View.OpenDistanceSnapDialog(); ui.Paint();
            Check(ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.collinear"))
                && ui.Canvas.Texts.Any(text => text.Value == L.Get("ds.showGuides")) == speed,
                "Collinear snap must appear in both preset systems; guide visibility belongs only to Speed presets.");
            if (speed)
                Check(ui.Canvas.Texts.Single(text => text.Value == L.Get("ds.collinear")).Y
                    == ui.Canvas.Texts.Single(text => text.Value == L.Get("ds.showGuides")).Y,
                    "Speed mode's independent collinear and guide controls must share a compact row.");
            SeedPreview();
            Check(Math.Abs(Candidate().X - 200) < .001, "Both preview systems must support collinear interpolation.");
            ui.ClickText(L.Get("ds.collinear"));
            Check(Math.Abs(Candidate().X - 200) > 1 && ui.View.Document.DistanceSnapCollinear,
                "The collinear toggle must change only the preview draft before Apply.");
            if (speed) ui.ClickText(L.Get("ds.showGuides"));
            ui.ClickText(L.Get("mac.cancel"));
            Check(ui.View.Document.DistanceSnapCollinear && ui.View.LibrarySettings.LazerDistanceGuidesVisible,
                "Cancel must discard both collinear and guide visibility changes.");
            ui.View.OpenDistanceSnapDialog(); ui.Paint();
            ui.ClickText(L.Get("ds.collinear"));
            if (speed) ui.ClickText(L.Get("ds.showGuides"));
            ui.ClickText(L.Get("library.apply"));
            Check(!ui.View.Document.DistanceSnapCollinear && ui.View.LibrarySettings.LazerDistanceGuidesVisible == !speed,
                "Apply must save map collinear snapping independently from Speed guide visibility.");
            ui.Key('Z', ctrl: true);
            Check(ui.View.Document.DistanceSnapCollinear && ui.View.LibrarySettings.LazerDistanceGuidesVisible == !speed,
                "Undo must restore map collinear snapping while retaining the global guide preference.");

            void SeedPreview()
            {
                var fruits = (List<MapPoint>)typeof(EditorView).GetField("dsPreviewFruits", Private)!.GetValue(ui.View)!;
                fruits.AddRange([new(0, 100), new(2, 300)]);
            }
            MapPoint Candidate()
            {
                var preview = ui.View.DistanceSnapPreviewBounds;
                float x = preview.X + 10 + 201f / 512 * (preview.Width - 20);
                float y = preview.Bottom - 12 - (preview.Height - 24) / 4;
                return (MapPoint)typeof(EditorView).GetMethod("DistanceSnapPreviewCandidate", Private)!.Invoke(ui.View, [x, y])!;
            }
        }
    }

    private static void WaitBase(Ui ui)
    {
        long now = ui.View.SliderMultiplierClock(); ui.View.SliderMultiplierClock = () => now + 1000;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (ui.View.SliderMultiplierValidationBusy && watch.ElapsedMilliseconds < 10000)
        { ui.Paint(); Thread.Sleep(1); }
        ui.Paint();
        Check(!ui.View.SliderMultiplierValidationBusy, "Base SV validation must finish.");
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
