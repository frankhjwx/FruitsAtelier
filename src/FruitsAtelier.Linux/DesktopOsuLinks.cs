using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Desktop;

internal static class DesktopOsuLinks
{
    private const string Id = "io.github.frankhjwx.FruitsAtelier.desktop";
    private const string Library = "FruitsAtelierAudio";
    private const int MaxLinkLength = 32768;

    internal static bool IsDefault => Default() != 0;
    internal static string? Resolve(string id) => id.Length != 0 && id != Id && Path.GetFileName(id) == id
        && Fallback(id, null) != 0 ? id : null;
    internal static bool TargetReady(OsuLinkPreferences preferences) => Resolve(preferences.TargetId) is not null;
    internal static IReadOnlyList<OsuLinkApplication> Discover()
    {
        var apps = new List<OsuLinkApplication>();
        var icon = Path.Combine(AppContext.BaseDirectory, "assets", "branding", "mark.png");
        Enumerate((id, name, path) =>
        {
            if (Resolve(id) is not null) apps.Add(new(id, name, icon, path));
        });
        return apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    internal static void Bind()
    {
        // The fallback picker is mandatory when FA owns the scheme.
        if (Discover().Count == 0) throw new InvalidOperationException(L.Get("osuLinks.targetInvalid"));
        string executable = Environment.ProcessPath ?? throw new InvalidOperationException(L.Get("osuLinks.clearFailed"));
        string icon = Path.Combine(AppContext.BaseDirectory, "assets", "branding", "app-icon.png");
        if (executable.Any(char.IsControl) || icon.Any(char.IsControl))
            throw new InvalidOperationException(L.Get("osuLinks.clearFailed"));
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "applications");
        Directory.CreateDirectory(folder);
        string command = executable.Replace("\\", "\\\\\\\\").Replace("\"", "\\\\\"").Replace("$", "\\\\$").Replace("`", "\\\\`").Replace("%", "%%");
        string entry = $"""
            [Desktop Entry]
            Type=Application
            Name=FruitsAtelier
            Exec="{command}" %u
            Icon={icon.Replace("\\", "\\\\")}
            Terminal=false
            MimeType=x-scheme-handler/osu;
            Categories=AudioVideo;Music;
            """ + "\n";
        string temporary = Path.Combine(folder, Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllText(temporary, entry);
            File.Move(temporary, Path.Combine(folder, Id), overwrite: true);
        }
        finally { File.Delete(temporary); }
        if (SetDefault(Id) == 0) throw new InvalidOperationException(L.Get("osuLinks.clearFailed"));
    }
    internal static void ClearBinding(string id)
    {
        if (!IsDefault) return;
        if (Resolve(id) is null) throw new InvalidOperationException(L.Get("osuLinks.targetInvalid"));
        if (SetDefault(id) == 0) throw new InvalidOperationException(L.Get("osuLinks.clearFailed"));
    }
    internal static void Forward(string link)
    {
        if (!Valid(link) || EditorTimestamp.IsEditorLink(link)) throw new InvalidOperationException(L.Get("osuLinks.invalid"));
        string id = OsuLinkPreferences.Load().TargetId;
        if (Resolve(id) is null || Fallback(id, link) == 0) throw new InvalidOperationException(L.Get("osuLinks.targetInvalid"));
    }

    private static bool Valid(string link) => link.Length <= MaxLinkLength && !link.Any(char.IsControl) && EditorTimestamp.IsOsuLink(link);

    // Desktop launchers start a second process for a URL. Only the active user's
    // editor accepts these links, and no shell commands or file paths cross the pipe.
    internal static bool RouteActivation(string[] args)
    {
        string name = "fruitsatelier-" + Environment.UserName;
        if (args is [var link] && Valid(link))
        {
            try
            {
                using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
                client.Connect(250);
                client.Write(Encoding.UTF8.GetBytes(link));
                return true;
            }
            catch (Exception error) when (error is IOException or TimeoutException or UnauthorizedAccessException) { }
        }
        _ = ReceiveLinks(name);
        return false;
    }
    private static async Task ReceiveLinks(string name)
    {
        try
        {
            using var pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance);
            while (true)
            {
                await pipe.WaitForConnectionAsync().ConfigureAwait(false);
                try
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
                    var data = new char[MaxLinkLength + 1];
                    int count = await reader.ReadBlockAsync(data, timeout.Token).ConfigureAwait(false);
                    string value = new(data, 0, count);
                    if (Valid(value)) Program.OpenLinks.Enqueue(value);
                }
                catch (Exception error) when (error is IOException or OperationCanceledException) { }
                finally { pipe.Disconnect(); }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { DesktopPaths.Log(error.Message); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Visitor(string id, string name, string path);
    [DllImport(Library, EntryPoint = "fa_is_default")] private static extern int Default();
    [DllImport(Library, EntryPoint = "fa_set_default")] private static extern int SetDefault(string id);
    [DllImport(Library, EntryPoint = "fa_discover")] private static extern void Enumerate(Visitor visit);
    [DllImport(Library, EntryPoint = "fa_fallback")] private static extern int Fallback(string id, string? uri);
}
