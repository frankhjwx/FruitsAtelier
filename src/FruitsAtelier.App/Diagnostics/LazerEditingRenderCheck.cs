using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Platform;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class LazerEditingRenderCheck
{
    internal static void Run(D2DCanvas canvas)
    {
        string language = L.Language;
        string folder = Path.GetFullPath("artifacts/tests/lazer-editing-native");
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (int dpi in new[] { 96, 144, 192 })
            foreach (var size in new[] { (980, 620), (1440, 900) })
            {
                L.SetLanguage(locale);
                var map = new MapDocument { DurationMs = 10000, BeatLengthMs = 480 };
                map.OriginalSections.Add(new OsuSection { Name = "Colours", Lines = { "Combo1: 96,192,240", "Combo2: 248,160,48" } });
                map.Fruits.AddRange([
                    new Fruit { TimeMs = 1200, X = 160 },
                    new Fruit { TimeMs = 1440, X = 280 },
                    new Fruit { TimeMs = 1920, X = 400 }
                ]);
                var editor = new EditorView(false);
                editor.LibrarySettings.Workspace = Path.Combine(folder, "workspace");
                editor.LibrarySettings.PlaybackLineFromBottom = .63;
                editor.LoadDocument(map);
                canvas.Resize(size.Item1 * dpi / 96, size.Item2 * dpi / 96, dpi);
                Paint();
                editor.OpenSettings(); Paint();
                var settings = editor.SettingsBounds;
                Click(settings.X + 40, settings.Y + 96 + 2 * 48);
                Paint("appearance-lighting");
                var lightingBounds = editor.HitLightingSettingsBounds;
                Click(lightingBounds.X + 10, lightingBounds.Y + lightingBounds.Height / 2);
                Paint("appearance-lighting-menu");
                editor.KeyDown(27, false, false); Paint();
                var beam = editor.FixedBeamColourBounds;
                Click(beam.X + 12, beam.Y + 16);
                Paint("appearance-fixed-beam");
                var picker = editor.BeamColourPickerBounds;
                Click(picker.X + 15, picker.Y + 16);
                Paint("beam-colour-picker");
                Click(size.Item1 / 2 - 150, size.Item2 / 2 + 150);
                editor.KeyDown('A', true, false);
                foreach (char digit in "#FF3388") editor.TextInput(digit);
                editor.KeyDown(13, false, false); Paint("beam-colour-chosen");
                editor.ApplySettings(persist: false);
                if (!editor.LibrarySettings.UseFixedHitLightingColour || editor.LibrarySettings.HitLightingColour != 0xFF3388)
                    throw new InvalidOperationException("Fixed beam colour did not apply.");
                editor.KeyDown(27, false, false); Paint();
                editor.OpenSettings(); Paint();
                Click(settings.X + 40, settings.Y + 96 + 8 * 48);
                Paint("settings-off");
                var toggle = editor.LazerEditingToggleBounds;
                Click(toggle.X + 10, toggle.Y + toggle.Height / 2); Paint("settings-on");
                editor.ApplySettings(persist: false);
                editor.KeyDown(27, false, false); Paint();
                if (!editor.IsLazerEditing || !editor.HitLightingEnabled || editor.LibrarySettings.PlaybackLineFromBottom != .63)
                    throw new InvalidOperationException("Native lazer settings did not apply or changed mapping preferences.");
                editor.UpdateTransport(1250, 10000, true, false, false, null, null);
                Paint("canvas");
                var zoom = editor.ZoomSliderBounds;
                Click(zoom.X + zoom.Width * (.6f - .25f) / .75f, zoom.Y + zoom.Height / 2);
                Thread.Sleep(220);
                Paint("game-screen-frame");
                var scaleLock = editor.CanvasScaleLockBounds;
                Click(scaleLock.X + 5, scaleLock.Y + 5);
                for (int axis = 0; axis < 2; axis++)
                {
                    zoom = editor.CanvasAxisZoomBounds(axis);
                    Click(zoom.Right - .01f, zoom.Y + zoom.Height / 2);
                }
                Thread.Sleep(220);
                Paint();
                var panPlot = editor.CanvasPlotBounds;
                float panX = panPlot.X + panPlot.Width / 2, panY = panPlot.Y + 20;
                editor.PointerDown(panX, panY, 1, false, false);
                editor.PointerMove(panX + 30, panY, false, false);
                editor.PointerUp(panX + 30, panY, 1);
                Paint("horizontal-pan");
                scaleLock = editor.CanvasScaleLockBounds;
                Click(scaleLock.X + 5, scaleLock.Y + 5);
                Thread.Sleep(220);
                Paint();
                var preview = editor.PreviewToggleBounds;
                if (!editor.CatchPreviewVisible && preview.Width > 0) Click(preview.X + preview.Width / 2, preview.Y + preview.Height / 2);
                Paint("preview");
                foreach (var mode in Enum.GetValues<CatchHitLightingMode>())
                {
                    editor.LibrarySettings.CatchHitLighting = mode;
                    Paint("lighting-" + mode);
                }
                editor.LibrarySettings.CatchHitLighting = CatchHitLightingMode.FollowMode;
                editor.LibrarySettings.LazerDistanceCustomSpeeds = [.25, .75, 1.3, 1.5, 1.75, 2, 2.5, 3];
                editor.OpenDistanceSnapDialog();
                Paint("distance-settings");
                var presetTab = editor.DistanceSnapDsModeBounds;
                Click(presetTab.X + 5, presetTab.Y + 5);
                Paint("distance-settings-ds");
                presetTab = editor.DistanceSnapSpeedModeBounds;
                Click(presetTab.X + 5, presetTab.Y + 5);
                Paint("distance-settings-speed");
                editor.KeyDown(27, false, false);
                if (!editor.DistanceSnapEnabled) editor.KeyDown('T', false, false);
                editor.KeyDown('2', false, false);
                editor.UpdateTransport(1250, 10000, true, false, false, null, null);
                Paint();
                var plot = editor.CanvasPlotBounds;
                var field = editor.PlayfieldBounds;
                float guideX = field.X + field.Width / 2;
                float guideY = plot.Bottom - (float)((1700 - editor.ViewStartMs) * editor.PixelsPerMs);
                editor.PointerMove(guideX, guideY, false, false);
                Paint("distance-snap");
                if (!editor.DistanceSnapEnabled || editor.PlayheadMs != 1250 || editor.LazerDistanceGuideCount == 0)
                    throw new InvalidOperationException("Native distance-snap capture must contain active guides at the requested map time.");
                editor.LibrarySettings.LazerDistanceGuidesVisible = false;
                Paint("distance-guides-hidden");
                if (!editor.DistanceSnapEnabled || editor.LazerDistanceGuideCount != 0)
                    throw new InvalidOperationException("Hidden guides must retain distance snapping.");
                editor.OpenSettings(); Paint();
                settings = editor.SettingsBounds;
                Click(settings.X + 40, settings.Y + 96 + 8 * 48);
                toggle = editor.LazerEditingToggleBounds;
                Click(toggle.X + 10, toggle.Y + toggle.Height / 2);
                editor.ApplySettings(persist: false);
                editor.KeyDown(27, false, false); Paint("mapping");
                if (editor.IsLazerEditing || editor.HitLightingEnabled || editor.LibrarySettings.PlaybackLineFromBottom != .63
                    || !map.ContentEquals(editor.Document) || editor.IsDirty || editor.WantsCapture)
                    throw new InvalidOperationException("Native mode roundtrip changed content, capture or retained mapping preferences.");

                void Click(float x, float y)
                { editor.PointerDown(x, y, 0, false, false); editor.PointerUp(x, y, 0); Paint(); }
                void Paint(string? name = null)
                {
                    canvas.Begin(); editor.Render(canvas, size.Item1, size.Item2);
                    canvas.End(capture: name is null ? null : () =>
                    {
                        var frame = canvas.CapturePixels();
                        using var output = new BinaryWriter(File.Create(Path.Combine(folder, $"{name}-{locale}-{size.Item1}x{size.Item2}-{dpi}.bmp")));
                        output.Write((ushort)0x4D42); output.Write(54 + frame.Pixels.Length); output.Write(0); output.Write(54);
                        output.Write(40); output.Write(frame.Width); output.Write(-frame.Height);
                        output.Write((ushort)1); output.Write((ushort)32); output.Write(0); output.Write(frame.Pixels.Length);
                        output.Write(0); output.Write(0); output.Write(0); output.Write(0); output.Write(frame.Pixels);
                    });
                }
            }
        }
        finally { L.SetLanguage(language); }
        AppLog.Write("Lazer editing native settings, mode retention and rendering checks passed.");
    }
}
