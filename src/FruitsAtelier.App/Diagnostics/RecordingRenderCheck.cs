using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class RecordingRenderCheck
{
    internal static void Run(D2DCanvas canvas)
    {
        string language = L.Language;
        string folder = Path.GetFullPath("artifacts/tests/recording");
        Directory.CreateDirectory(folder);
        File.Copy("tests/FruitsAtelier.Audio.Tests/Fixtures/quiet-tone.ogg", Path.Combine(folder, "song.ogg"), true);
        File.Copy("tests/FruitsAtelier.App.Tests/Fixtures/video-with-audio.flv", Path.Combine(folder, "video.flv"), true);
        File.Copy("assets/ui/catch/scoreboard-explosion-1@2x.png", Path.Combine(folder, "sprite.png"), true);
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var map = DemoMap.Create();
                map.SourcePath = Path.Combine(folder, "map.osu");
                map.AudioPath = Path.Combine(folder, "song.ogg");
                map.OriginalSections.Add(new OsuSection { Name = "Events", Lines = {
                    "Video,200,\"video.flv\"", "Sprite,Background,Centre,\"sprite.png\",320,240",
                    " F,0,0,4000,1", "Sample,600,0,\"song.ogg\",50" } });
                var view = new EditorView(false);
                view.LibrarySettings.Workspace = folder;
                view.LibrarySettings.EnableVideoStoryboard = false;
                view.LoadDocument(map); view.CloseLibrary();
                view.UpdateTransport(0, 0, false, false, false, null, map.AudioPath);
                int w = 1280, h = 800;
                string output = Path.Combine(folder, locale + ".mp4");
                view.CreateRecordingSurface = (width, height) => new D2DCanvas(0, width, height, 96);
                view.RequestRecordingExport = () => view.BeginRecordingExport(output);
                canvas.Resize(w, h, 96);
                Wait(() => !view.LibraryOpening);
                view.OpenRecording();
                if (!view.RecordingVisible) throw new InvalidOperationException(view.StatusMessage);
                Wait(() => view.RecordingReady);
                var bar = view.RecordingTimeline;
                int seconds = locale == "en" ? 3 : 1;
                Click(bar.X + bar.Width * seconds / 30, bar.Y + 10);
                var panel = view.SettingsBounds;
                Click(bar.X + bar.Width * .625f, panel.Bottom - 105);
                if (Math.Abs(view.RecordingSettings!.EndMs - seconds * 1000) > 1) throw new Exception("Trim");
                Paint("preview");
                if (locale == "en") Click(panel.Right - 155, panel.Y + 85);
                else
                {
                    Click(panel.Right - 155, panel.Y + 235);
                    Click(panel.Right - 70, panel.Y + 285);
                    Click(panel.Right - 280, panel.Y + 465);
                    Click(panel.Right - 90, panel.Y + 465);
                    if (view.RecordingSettings is not { TwoPass: false, Gameplay: false, Music: false, Hitsounds: false, Samples: true })
                        throw new Exception("Single pass with storyboard audio");
                }
                File.WriteAllText(output, "original");
                Click(panel.Right - 100, panel.Bottom - 40);
                if (!view.RecordingBusy) throw new Exception("Export");
                view.KeyDown(27, false, false);
                Wait(() => !view.RecordingBusy);
                if (File.ReadAllText(output) != "original") throw new Exception("Cancelled output changed.");
                Click(panel.Right - 100, panel.Bottom - 40);
                Thread.Sleep(800); Paint("progress");
                Wait(() => !view.RecordingBusy);
                if (new FileInfo(output).Length < 1024) throw new InvalidOperationException(view.RecordingMessage);
                w = 940; h = 560;
                canvas.Resize(w * 3 / 2, h * 3 / 2, 144);
                Paint("small");
                view.Wheel(w - 50, 250, -1000, false); Paint("scroll");
                view.StopRecording();

                void Click(float x, float y)
                {
                    view.PointerDown(x, y, 0, false, false); view.PointerUp(x, y, 0); Paint();
                }
                void Wait(Func<bool> done)
                {
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    do
                    {
                        Paint(); Thread.Sleep(5);
                        if (timer.Elapsed.TotalSeconds > 60) throw new TimeoutException(view.RecordingMessage);
                    } while (!done());
                }
                void Paint(string? name = null)
                {
                    canvas.Begin(); view.Render(canvas, w, h);
                    canvas.End(capture: name is null ? null : () =>
                    {
                        var frame = canvas.CapturePixels();
                        using var file = new BinaryWriter(File.Create(Path.Combine(folder, $"{name}-{locale}.bmp")));
                        file.Write((ushort)0x4D42); file.Write(54 + frame.Pixels.Length); file.Write(0); file.Write(54);
                        file.Write(40); file.Write(frame.Width); file.Write(-frame.Height);
                        file.Write((ushort)1); file.Write((ushort)32); file.Write(0); file.Write(frame.Pixels.Length);
                        file.Write(0); file.Write(0); file.Write(0); file.Write(0); file.Write(frame.Pixels);
                    });
                }
            }
        }
        finally { L.SetLanguage(language); }
    }
}
