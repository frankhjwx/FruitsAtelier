using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using FruitsAtelier.Core;

namespace FruitsAtelier.Desktop;

internal sealed class DesktopOsuBrowser : NativeControlHost
{
    private static DesktopOsuBrowser? active;
    private static Task stopped = Task.CompletedTask;
    private Process? child;
    private string? target;
    internal Action<string, string>? EditorLink;
    internal BrowserState State { get; private set; } = new();

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        var window = base.CreateNativeControlCore(parent);
        active = this;
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "FruitsAtelier.Browser"))
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
            ArgumentList = { window.Handle.ToString(), TopLevel.GetTopLevel(this)!.TryGetPlatformHandle()!.Handle.ToString(),
                             OsuBrowser.ProfileDirectory }
        };
        start.Environment["GDK_BACKEND"] = "x11";
        try
        {
            child = Process.Start(start) ?? throw new IOException(start.FileName);
            _ = Listen(child);
            if (target is not null) Send("open " + target);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException)
        {
            DesktopPaths.Log(error.Message);
            State = new(Failed: true);
        }
        return window;
    }

    private async Task Listen(Process source)
    {
        try
        {
            while (await source.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
                Dispatcher.UIThread.Post(() => { if (child == source) Update(line); });
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException) { }
        finally
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (child != source) return;
                State = new(Failed: true);
                Stop();
            });
        }
    }

    private void Update(string line)
    {
        string[] fields = line.Split('\t');
        if (fields.Length != 3) return;
        if (fields[0] == "state" && int.TryParse(fields[1], out int flags))
        {
            string? page = OsuBrowser.IsWebLink(fields[2]) ? fields[2] : null;
            State = new(page, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0);
        }
        else if (fields[0] == "edit" && OsuBrowser.IsWebsite(fields[2]) && EditorTimestamp.IsEditorLink(fields[1]))
            EditorLink?.Invoke(fields[1], fields[2]);
    }

    internal bool Ready => child is not null;
    internal void OpenFixture(Uri page)
    {
        if (!page.IsLoopback || page.Scheme != Uri.UriSchemeHttp) throw new ArgumentException(nameof(page));
        Send("open " + page.AbsoluteUri);
    }

    internal void Open(string url)
    {
        if (target == url || !OsuBrowser.IsWebsite(url)) return;
        target = url;
        var current = OsuBrowser.PageContext(State.Url);
        var requested = OsuBrowser.PageContext(url);
        if (current.Map <= 0 || current.Map != requested.Map || current.Set != requested.Set) Send("open " + url);
    }

    internal void Execute(BrowserCommand command, string? mapUrl)
    {
        switch (command)
        {
            case BrowserCommand.Back: Send("back"); break;
            case BrowserCommand.Forward: Send("forward"); break;
            case BrowserCommand.Refresh when mapUrl != null && OsuBrowser.IsWebsite(mapUrl): Send("open " + mapUrl); break;
            case BrowserCommand.External when (State.Url ?? mapUrl) is { } url && OsuBrowser.IsWebLink(url):
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                break;
        }
    }

    private void Send(string command)
    {
        if (child is null || command.Any(char.IsControl)) return;
        try { child.StandardInput.WriteLine(command); }
        catch (IOException) { State = new(Failed: true); Stop(); }
    }

    internal static void FocusEditor() => active?.Send("focus");
    internal static void Close() => active?.Stop();
    internal static Task WhenClosed => stopped;
    private void Stop()
    {
        if (active == this) active = null;
        var process = child;
        child = null;
        if (process is not null) stopped = Finish(process);
    }
    private static async Task Finish(Process process)
    {
        using (process)
        {
            process.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().ConfigureAwait(false);
            }
        }
    }
    protected override void DestroyNativeControlCore(IPlatformHandle control)
    {
        Stop();
        base.DestroyNativeControlCore(control);
    }
    internal static async Task ClearDataAsync()
    {
        await stopped.ConfigureAwait(false);
        string profile = OsuBrowser.ProfileDirectory;
        if (Directory.Exists(profile)) Directory.Delete(profile, recursive: true);
    }
}
