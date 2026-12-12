using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class PlaybackPreferenceTests
{
    public static void Run()
    {
        string language = L.Language;
        string path = Path.GetFullPath("artifacts/tests/playback-preferences/settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var ui = new Ui();
                var map = new MapDocument { IsDemo = false, DurationMs = 10000 };
                map.Fruits.Add(new() { TimeMs = 5000, X = 256 }); ui.LoadDocument(map);
                ui.View.LibrarySettings.Workspace = Path.GetFullPath("artifacts/tests/playback-preferences/workspace");
                var before = ui.View.Document.DeepClone();
                ui.View.SetPlaybackSpeed(.25);
                var pitchRequests = new List<bool>();
                ui.View.RequestPlaybackSpeed = _ => pitchRequests.Add(ui.View.PlaybackAdjustPitch);
                Check(!ui.View.PlaybackAdjustPitch, "Varispeed defaults off");
                OpenAudio();
                var row = ui.View.VarispeedSettingsBounds;
                bool HintVisible() => ui.Canvas.Texts.Any(t => t.Value.Length > 8 && L.Get("settings.varispeedHint").StartsWith(t.Value, StringComparison.Ordinal));
                ui.View.PointerMove(row.Right - 8, row.Y + 10, false, false); ui.Paint();
                Check(HintVisible(), "Hovering the far side of the Varispeed row reveals pitch details");
                ui.View.PointerMove(row.X, row.Y - 8, false, false); ui.Paint();
                Check(!HintVisible(), "Pitch details disappear outside the row");
                ui.ClickText(L.Get("settings.varispeedOff"));
                Check(!ui.View.PlaybackAdjustPitch, "Varispeed remains a draft until Apply");
                ui.Key(27); OpenAudio(); ui.View.ApplySettings(path);
                Check(!ui.View.LibrarySettings.Varispeed, "Cancel discards varispeed draft");
                ui.ClickText(L.Get("settings.varispeedOff")); ui.View.ApplySettings(path);
                Check(LibrarySettings.Load(path).Varispeed && ui.View.PlaybackAdjustPitch
                    && ui.View.PlaybackSpeed == .25 && pitchRequests.SequenceEqual([true]),
                    "Apply persists varispeed and updates pitch at unchanged speed");
                ui.ClickText(L.Get("settings.varispeedOn")); ui.View.ApplySettings(path);
                Check(!LibrarySettings.Load(path).Varispeed && !ui.View.PlaybackAdjustPitch
                    && pitchRequests.SequenceEqual([true, false]), "Disabling varispeed restores tempo mode");
                ui.Key(27);
                foreach (bool varispeed in new[] { false, true })
                foreach (var mods in new[] { CatchMods.None, CatchMods.DoubleTime, CatchMods.HalfTime })
                foreach (int exit in new[] { 112, 113, 0 })
                {
                    ui.View.LibrarySettings.Varispeed = varispeed;
                    ui.View.LibrarySettings.TestplayMods = mods;
                    ui.View.SetPlaybackSpeed(.25);
                    ui.View.StartTestplay(); ui.Paint();
                    Check(ui.View.IsTestplaying, "Testplay starts");
                    Check(ui.View.PlaybackAdjustPitch == (varispeed || mods != CatchMods.None), "Varispeed and DT/HT use the configured pitch behavior");
                    if (exit == 0) ui.View.StopTestplay();
                    else { ui.Key(exit); ui.View.KeyUp(exit); }
                    Check(!ui.View.IsTestplaying && ui.View.PlaybackSpeed == 1, "Every testplay exit resets 25% editing speed to 100%");
                }
                Check(before.ContentEquals(ui.View.Document) && !ui.View.IsDirty, "Playback preferences preserve content and history");
                ui.View.NewProject();
                void OpenAudio() { ui.View.OpenSettings(); ui.Paint(); ui.ClickText(L.Get("settings.audio")); }
            }
        }
        finally { L.SetLanguage(language); }
        Console.WriteLine("PASS varispeed persistence, cancellation, pitch updates and testplay exits");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
