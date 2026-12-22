using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Media;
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
        var preparation = new RecordingProgress(0, 25, 100, 2);
        if (preparation.Fraction(2) != .25 || preparation.Remaining(2) != 6)
            throw new Exception("Audio preparation ETA");
        WriteStereoSong(Path.Combine(folder, "stereo.wav"));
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
                map.AudioPath = Path.Combine(folder, locale == "en" ? "stereo.wav" : "song.ogg");
                map.OriginalSections.Add(new OsuSection { Name = "Events", Lines = {
                    "Video,200,\"video.flv\"", "Sprite,Background,Centre,\"sprite.png\",320,240",
                    " F,0,0,4000,1", "Sample,600,0,\"song.ogg\",50" } });
                if (locale == "en") map.OriginalSections.Last().Lines.Add("Sample,1000,0,\"stereo.wav\",100");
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
                if (locale == "en") CheckStereo(folder, output);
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

    private static void WriteStereoSong(string path)
    {
        // Opposite polarities cancel if music gets folded down while mixing a mono effect.
        const int rate = HitsoundSamples.SampleRate, bytes = rate * 3 * 4;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8); writer.Write(36 + bytes); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)1); writer.Write((short)2); writer.Write(rate);
        writer.Write(rate * 4); writer.Write((short)4); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(bytes);
        for (int i = 0; i < rate * 3; i++)
        {
            short value = (short)(24000 * Math.Sin(2 * Math.PI * 440 * i / rate));
            writer.Write(value);
            writer.Write((short)-value);
        }
    }

    private static void CheckStereo(string folder, string output)
    {
        using var audio = new MemoryStream();
        RecordingExport.DecodeStereo(RecordingExport.FindEncoder()!, folder, output, 0, 3,
            stream => stream.CopyTo(audio), CancellationToken.None);
        var pcm = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(audio.GetBuffer().AsSpan(0, (int)audio.Length));
        const int rate = HitsoundSamples.SampleRate;
        if (pcm.Length < 2 * rate * 2) throw new Exception("Truncated recording audio");
        float before = 0, overlap = 0, peak = 0;
        for (int i = 0; i < pcm.Length; i += 2)
        {
            float side = Math.Abs(pcm[i] - pcm[i + 1]) / 2;
            if (i < rate) before = Math.Max(before, side);
            if (i > 3 * rate) overlap = Math.Max(overlap, side);
            peak = Math.Max(peak, Math.Max(Math.Abs(pcm[i]), Math.Abs(pcm[i + 1])));
        }
        if (!(before > .2f && overlap > 1.5f * before && peak < 1))
            throw new Exception($"Recording stereo mix {before}, {overlap}, peak {peak}");
    }
}
