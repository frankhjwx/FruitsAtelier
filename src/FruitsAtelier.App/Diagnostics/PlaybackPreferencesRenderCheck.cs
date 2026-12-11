using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class PlaybackPreferencesRenderCheck
{
    internal static void Run(D2DCanvas canvas)
    {
        string language = L.Language;
        string folder = Path.GetFullPath("artifacts/tests/playback-preferences/native");
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (int dpi in new[] { 96, 144, 192 })
            foreach (var size in new[] { (980, 620), (1440, 900) })
            {
                L.SetLanguage(locale);
                var editor = new EditorView(false);
                editor.LoadDocument(new MapDocument { IsDemo = false });
                editor.LibrarySettings.Workspace = Path.Combine(folder, "workspace");
                canvas.Resize(size.Item1 * dpi / 96, size.Item2 * dpi / 96, dpi);
                editor.OpenAudioDiagnosticSettings(0); Paint();
                var bounds = editor.VarispeedSettingsBounds;
                if (bounds.Bottom > editor.SettingsBounds.Bottom - 100)
                    throw new InvalidOperationException("Varispeed control overlaps the Settings footer.");
                editor.PointerDown(bounds.X + 20, bounds.Y + 16, 0, false, false);
                editor.PointerUp(bounds.X + 20, bounds.Y + 16, 0); Paint();
                editor.ApplySettings(Path.Combine(folder, "settings.json"));
                if (!editor.LibrarySettings.Varispeed || !editor.PlaybackAdjustPitch || editor.IsDirty)
                    throw new InvalidOperationException("Native varispeed toggle did not apply without editing content.");
                Paint(capture: true);
                editor.NewProject();

                void Paint(bool capture = false)
                {
                    canvas.Begin(); editor.Render(canvas, size.Item1, size.Item2);
                    canvas.End(capture: !capture ? null : () =>
                    {
                        var frame = canvas.CapturePixels();
                        using var output = new BinaryWriter(File.Create(Path.Combine(folder, $"audio-{locale}-{size.Item1}x{size.Item2}-{dpi}.bmp")));
                        output.Write((ushort)0x4D42); output.Write(54 + frame.Pixels.Length); output.Write(0); output.Write(54);
                        output.Write(40); output.Write(frame.Width); output.Write(-frame.Height);
                        output.Write((ushort)1); output.Write((ushort)32); output.Write(0); output.Write(frame.Pixels.Length);
                        output.Write(0); output.Write(0); output.Write(0); output.Write(0); output.Write(frame.Pixels);
                    });
                }
            }
        }
        finally { L.SetLanguage(language); }
        AppLog.Write("Playback preference native input and rendering checks passed.");
    }
}
