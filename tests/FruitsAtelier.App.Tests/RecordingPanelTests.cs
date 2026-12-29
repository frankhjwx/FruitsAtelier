using FruitsAtelier.App.Media;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class RecordingPanelTests
{
    internal static void Run()
    {
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "de", "zh-CN" })
            {
                L.SetLanguage(locale);
                var ui = new Ui(false);
                var view = ui.View;
                view.LibrarySettings.CatchHitLighting = CatchHitLightingMode.Off;
                view.LibrarySettings.UseFixedHitLightingColour = true;
                view.LibrarySettings.HitLightingColour = 0x16C2EF;
                var snapshot = view.Document.DeepClone();
                double before = view.PlayheadMs;
                ui.ClickText(L.Get("ui.view"));
                ui.ClickText(L.Get("recording.title"));
                for (int i = 0; i < 500 && !view.RecordingReady; i++) { Thread.Sleep(5); ui.Paint(); }
                Check(view.RecordingReady, "Recording did not open. " + view.RecordingMessage);
                var defaults = view.RecordingSettings!;
                Check(defaults is { Dim: 90, Gameplay: true, Background: true, Storyboard: true, Video: true,
                    Music: true, Hitsounds: true, Samples: true, TwoPass: true, BreakIndicators: false }, "Defaults");
                Check(!view.CanDropAudio && !view.PrepareFileOperation(), "Modal ownership");
                ui.Key(46); ui.Key('Z', ctrl: true);
                var timeline = view.RecordingTimeline;
                ui.Click(timeline.X + timeline.Width * 320 / (float)defaults.EndMs, timeline.Y + 8);
                Check(ui.Canvas.Sprites.Count(s => s.Additive && s.Tint == 0x16C2EF) == 2,
                    "Recording uses the fixed beam tint and its own visibility preference.");
                ui.ClickText(L.Get("recording.breaks"));
                ui.ClickText(L.Get("recording.lighting"));
                Check(!ui.Canvas.Sprites.Any(s => s.Tint == 0x16C2EF), "Recording can hide the fixed beam.");
                ui.ClickText(L.Get("testplay.showCombo"));
                Check(view.RecordingSettings is { BreakIndicators: true, Lighting: false, Combo: false }, "Skin switches");
                ui.ClickText(L.Get("recording.sbOnly"));
                Check(view.RecordingSettings is { Gameplay: false, Dim: 0, Background: true, Video: true, Storyboard: true,
                    Music: true, Samples: true, Hitsounds: true }, "SB only");
                ui.ClickText(L.Get("recording.gameplay"));
                ui.ClickText(L.Get("recording.passes"));
                ui.ClickText(L.Get("volume.music"));
                ui.ClickText(L.Get("volume.hitsound"));
                Check(view.RecordingSettings is { Music: false, Hitsounds: false, Samples: true, TwoPass: false }, "Independent channels");
                ui.ClickText(L.Get("recording.samples"));
                var bar = view.RecordingTimeline;
                view.PointerDown(bar.X + 5, bar.Y + 5, 0, false, false);
                Check(view.WantsCapture, "Scrub capture");
                view.PointerMove(bar.X + bar.Width * .25f, bar.Y, false, false);
                view.PointerUp(bar.X + bar.Width * .25f, bar.Y, 0);
                ui.Paint();
                Check(!view.WantsCapture && Math.Abs(view.RecordingPosition - defaults.EndMs / 4) < .01, "Scrub position");
                ui.ClickText(L.Get("recording.start"));
                ui.Click(bar.X + bar.Width * .75f, bar.Y + 4);
                ui.ClickText(L.Get("recording.end"));
                var clip = view.RecordingSettings!;
                Check(Math.Abs(clip.EstimatedMB - defaults.Seconds * defaults.Kbps / 16000) < .01, "Trimmed silent size");
                Check(clip.FrameTime(0) == clip.StartMs && clip.FrameTime(clip.FrameCount - 1) < clip.EndMs, "Half-open frame range");
                ui.Key(37);
                Check(Math.Abs(view.RecordingPosition - clip.EndMs + 1000d / clip.Fps) < .01, "Frame stepping");
                ui.Resize(940, 540);
                view.Wheel(900, 340, -1200, false); ui.Paint();
                ui.ClickText(L.Get("recording.samples"));
                Check(view.RecordingSettings!.Samples, "Scrolled controls");
                ui.Key(27);
                Check(!view.RecordingVisible && !view.IsDirty && view.PlayheadMs == before && snapshot.ContentEquals(view.Document), "Editor state");
            }
            Preferences();
            BreakIndicators();
            var progress = new RecordingProgress(1, 30, 60, 3);
            Check(progress.Fraction(2) == .25 && progress.Remaining(2) == 9, "Pass one ETA");
            progress = new(2, 0, 60, 0);
            Check(progress.Fraction(2) == .5 && progress.Remaining(2) is null, "Pass boundary");
            Console.WriteLine("Recording panel checks passed.");
        }
        finally { L.SetLanguage(language); }
    }

    private static void Preferences()
    {
        var ui = new Ui(false);
        var view = ui.View;
        string root = OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetFullPath("artifacts/tests/recording");
        string folder = Path.Combine(root, $"settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "preferences.json");
        try
        {
            view.RequestViewPreference = () => view.LibrarySettings.Save(path);
            view.OpenRecording();
            ui.Paint();
            var panel = view.SettingsBounds;
            Check(panel.X > 0 && panel.Y > 0 && ui.Canvas.Outlines.Any(x => x.Bounds == panel), "Modal frame");
            ui.Click(panel.Right - 95, panel.Y + 199);
            foreach (char digit in "3.125") view.TextInput(digit);
            ui.Key(13);
            Check(view.RecordingSettings!.Kbps == 3125, "Typed Mbps");
            ui.Click(panel.Right - 95, panel.Y + 327);
            view.PasteFieldText("43"); ui.Key(13);
            Check(view.RecordingSettings.Dim == 43, "Typed dim");
            ui.Click(panel.Right - 95, panel.Y + 327);
            view.TextInput('8'); ui.Key(27);
            Check(view.RecordingSettings.Dim == 43 && !view.IsEditingText, "Escape keeps the committed number");
            ui.ClickText(L.Get("recording.breaks"));
            ui.ClickText(L.Get("volume.music"));
            ui.ClickText(L.Get("recording.passes"));
            ui.ClickText(L.Get("recording.sbOnly"));
            var expected = view.RecordingSettings.Snapshot();
            ui.Key(27);
            ui.LoadDocument(DemoMap.Create());
            view.OpenRecording(); ui.Paint();
            Check(view.RecordingSettings!.Snapshot() == expected, "Preferences across maps");
            view.StopRecording();
            var restored = new Ui(false);
            restored.View.LibrarySettings.Recording = LibrarySettings.Load(path).Recording;
            restored.View.OpenRecording(); restored.Paint();
            Check(restored.View.RecordingSettings!.Snapshot() == expected &&
                expected is { Music: false, BreakIndicators: true, TwoPass: false, Dim: 0, Gameplay: false }, "Preferences after restart");
            restored.ClickText(L.Get("recording.gameplay"));
            Check(restored.View.RecordingSettings.Dim == 43, "Gameplay dim after restart");
            restored.View.StopRecording();
        }
        finally { Directory.Delete(folder, true); }
    }

    private static void BreakIndicators()
    {
        var ui = new Ui(false);
        var map = DemoMap.Create();
        map.OriginalSections.Add(new OsuSection { Name = "Events", Lines = { "2,18500,23500" } });
        ui.LoadDocument(map);
        string root = OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetFullPath("artifacts/tests/recording");
        string folder = Path.Combine(root, $"skin-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string file in new[] { "section-pass.png", "section-fail.png", "arrow-warning.png" })
                File.Copy(Path.Combine(AppContext.BaseDirectory, "assets", "ui", "catch", "scoreboard-explosion-1@2x.png"),
                    Path.Combine(folder, file));
            ui.View.LoadSkin(folder);
            ui.View.OpenRecording();
            for (int i = 0; i < 500 && !ui.View.RecordingReady; i++) { Thread.Sleep(5); ui.Paint(); }
            Check(ui.View.RecordingReady, ui.View.RecordingMessage);
            AssertImages(false);
            ui.ClickText(L.Get("recording.breaks"));
            AssertImages(true);
            ui.ClickText(L.Get("recording.sbOnly"));
            AssertImages(false);
        }
        finally { ui.View.StopRecording(); Directory.Delete(folder, true); }

        void AssertImages(bool visible)
        {
            var bar = ui.View.RecordingTimeline;
            void Seek(int ms) => ui.Click(bar.X + bar.Width * ms / 30000, bar.Y + 8);
            float Dim() => ui.Canvas.PaintCalls.Last(p => p.Color == 0 && p.FillBounds?.Width == bar.Width).Opacity;
            Seek(20000);
            float expected = ui.View.RecordingSettings!.Gameplay ? .6f : 0;
            Check(Math.Abs(Dim() - expected) < .001f, "Break brightens independently of warning images");
            Seek(23600);
            Check(Math.Abs(Dim() - (expected > 0 ? .9f : 0)) < .01f, "Dim restored after break");
            Seek(19000);
            Check(ui.Canvas.Images.Any(i => Path.GetFileName(i.Path) is "section-pass.png" or "section-fail.png") == visible, "Section image");
            Seek(22100);
            Check(ui.Canvas.Images.Count(i => i.Path.EndsWith("arrow-warning.png")) == (visible ? 4 : 0), "Break arrows");
        }
    }

    private static void Check(bool result, string message)
    {
        if (!result) throw new InvalidOperationException(message);
    }
}
