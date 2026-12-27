using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia;
using Avalonia.Layout;
using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Media;
using FruitsAtelier.Core;

namespace FruitsAtelier.Desktop;

internal sealed partial class DesktopWindow
{
    private async Task LinuxInputCheck()
    {
        View.ShowLibrary();
        editor.Refresh();
        editor.Focus();
        string? copied = null;
        View.RequestCopyText = text => copied = text;
        string id = TryGetPlatformHandle()!.Handle.ToString();
        using var keyboard = Process.Start(new ProcessStartInfo("xdotool")
        {
            ArgumentList = { "windowfocus", id, "key", "--window", id, "--delay", "40",
                "ctrl+f", "t", "w", "o", "space", "w", "o", "r", "d", "s", "ctrl+a", "ctrl+c" }
        })!;
        await keyboard.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        if (keyboard.ExitCode != 0) throw new InvalidOperationException("X11 keyboard input failed");
        await WaitForCheck(() => copied is not null, "Ctrl+C did not copy the library query");
        if (copied != "two words") throw new InvalidOperationException($"Incorrect X11 text input '{copied}'");
        Console.WriteLine("PASS native X11 text input and Ctrl+F/A/C shortcuts");
    }

    private async Task LinuxPackageCheck()
    {
        string folder = Path.Combine(DesktopPaths.Artifacts, DesktopPaths.CheckFolder, "package", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string sample = Path.Combine(folder, "试听 sample.wav");
        File.WriteAllBytes(sample, HitsoundSamples.CreateWave(CatchObjectKind.Fruit));
        var wave = await DesktopWaveformDecoder.Load(sample, default);
        if (wave.Peak(0, wave.DurationMs) <= 0) throw new InvalidDataException("Empty waveform");
        using var player = new DesktopAudio(muted: true);
        await player.LoadAsync(sample);
        if (!player.State.CanPlay) throw new InvalidDataException(player.State.Error);
        player.MonitorPcm();
        player.Play();
        await WaitForCheck(() => player.RenderedOnset > 0, "No music PCM reached the audio callback");
        Console.WriteLine("PASS packaged decoder, waveform and muted device output");

        string video = Path.Combine(folder, "preview.mp4");
        var options = new RecordingOptions(new() { Width = 320, Height = 180, Fps = 30, Kbps = 800 }) { EndMs = 500 };
        RecordingExport.Run(video, options, sample, [], (w, h) => new DesktopRecordingSurface(w, h),
            (canvas, time) =>
            {
                canvas.Fill(new(0, 0, options.Width, options.Height), 0x184060);
                canvas.Fill(new((float)time / 2, 20, 60, 60), 0xFFFFFF);
                return true;
            }, _ => { }, default);
        if (VideoMetadata.Read(video) is not { Width: 320, Height: 180, HasAudio: true })
            throw new InvalidDataException("Recorded clip metadata did not match");
        using (var decoder = new VideoPlayback(video))
        {
            bool colored = false;
            await WaitForCheck(() => decoder.WithFrame(100, false, 1, frame => colored = frame.Pixels[0] > 20),
                "Cannot decode the recorded clip");
            if (!colored) throw new InvalidDataException("Recorded frame is blank");
        }
        Console.WriteLine("PASS two-pass MP4 recording, audio probe and decoded frame");

        var map = new MapDocument { IsDemo = false, DurationMs = 10000, AudioPath = sample };
        SongSetup.Set(map, "General", "Mode", "2");
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500 });
        map.Fruits.Add(new() { TimeMs = 1001, X = 140 });
        Guid id = Guid.NewGuid();
        var report = await Task.Run(() => MapsetVerifierClient.AnalyzeAsync([new(id, "Rain", map)], true, default));
        if (report.UpstreamTag.Length == 0 || report.Difficulties.Single().Id != id)
            throw new InvalidDataException("Packaged verifier returned the wrong fixture");
        Console.WriteLine($"PASS Mapset Verifier {report.UpstreamTag} using .NET {report.RuntimeVersion}");
    }

    private async Task LinuxBrowserCheck()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        var page = new Uri($"http://127.0.0.1:{endpoint.Port}/test");
        osuBrowser = new DesktopOsuBrowser
        {
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(40), Width = 600, Height = 300
        };
        editorRoot.Children.Add(osuBrowser);
        await WaitForCheck(() => osuBrowser.Ready, "No X11 browser host");
        osuBrowser.OpenFixture(page);
        using var client = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(15));
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        if (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)) is not "GET /test HTTP/1.1")
            throw new InvalidDataException("Unexpected WebKit request");
        while (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)) is { Length: > 0 }) { }
        const string html = "<!doctype html><style>body{background:#208354}</style><h1>FruitsAtelier</h1><input autofocus>";
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: {html.Length}\r\nConnection: close\r\n\r\n{html}"));
        await WaitForCheck(() => osuBrowser.State is { Failed: false, Loading: false } state && state.Url == page.AbsoluteUri,
            "WebKit did not load the local fixture");
        osuBrowser.IsVisible = false;
        await Task.Delay(100);
        osuBrowser.Width = 540;
        osuBrowser.IsVisible = true;
        await Task.Delay(500);
        if (osuBrowser.State.Failed || osuBrowser.State.Url != page.AbsoluteUri)
            throw new InvalidOperationException("The browser lost its page while hidden");
        DesktopOsuBrowser.Close();
        await DesktopOsuBrowser.WhenClosed;
        Console.WriteLine("PASS WebKitGTK navigation, resize and retained page");
    }

    private static async Task WaitForCheck(Func<bool> ready, string error)
    {
        long deadline = Environment.TickCount64 + 15000;
        while (!ready())
        {
            if (Environment.TickCount64 > deadline) throw new TimeoutException(error);
            await Task.Delay(30);
        }
    }
}
