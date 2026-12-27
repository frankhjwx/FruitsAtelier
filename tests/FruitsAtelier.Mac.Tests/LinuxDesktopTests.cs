#if LINUX_HOST
using System.Diagnostics;
using FruitsAtelier.App.Platform;
using FruitsAtelier.Core;
using FruitsAtelier.Desktop;

internal static class LinuxDesktopTests
{
    public static async Task Run(string root)
    {
        string home = Path.Combine(root, "home"), data = Path.Combine(root, "data"), config = Path.Combine(root, "config");
        if (!OperatingSystem.IsLinux() || !Path.GetFileName(root).StartsWith("desktop.", StringComparison.Ordinal) ||
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) != home ||
            Environment.GetEnvironmentVariable("XDG_DATA_HOME") != data ||
            Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") != config ||
            Directory.Exists(config) || Directory.Exists(data))
            throw new InvalidOperationException("Linux integration tests require a fresh isolated desktop profile.");

        if (!new LibrarySettings().Workspace.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            Path.GetDirectoryName(LibrarySettings.SettingsPath) != Path.Combine(config, "FruitsAtelier") ||
            Path.GetDirectoryName(AcknowledgementsPreference.SettingsPath) != Path.Combine(config, "FruitsAtelier") ||
            Path.GetDirectoryName(OsuLinkPreferences.DefaultPath) != Path.Combine(config, "FruitsAtelier") ||
            OsuBrowser.ProfileDirectory != Path.Combine(data, "FruitsAtelier", "Browser", "osu"))
            throw new InvalidOperationException("A fresh Linux profile resolved paths outside its isolated directories.");
        Console.WriteLine("PASS isolated workspace and XDG paths before first launch");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(config);

        string name = "回收站 sample.osu", sample = Path.Combine(home, name);
        File.WriteAllText(sample, "fixture");
        SystemTrash.Recycle([sample]);
        if (File.Exists(sample) || File.ReadAllText(Path.Combine(data, "Trash", "files", name)) != "fixture")
            throw new InvalidOperationException("The recoverable trash entry is missing.");
        Console.WriteLine("PASS GIO trash preserves the file and its Unicode name");

        const string id = "fruits-client-fixture.desktop", link = "osu://b/123";
        string apps = Path.Combine(data, "applications"), client = Path.Combine(home, "client");
        Directory.CreateDirectory(apps);
        File.WriteAllText(client, "#!/bin/sh\nprintf '%s' \"$1\" > \"$HOME/forwarded\"\n");
        File.SetUnixFileMode(client, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(apps, id), $"""
            [Desktop Entry]
            Type=Application
            Name=Fixture client
            Exec="{client}" %u
            MimeType=x-scheme-handler/osu;
            """ + "\n");
        using var update = Process.Start(new ProcessStartInfo("update-desktop-database") { ArgumentList = { apps } })!;
        await update.WaitForExitAsync();
        if (update.ExitCode != 0 || !DesktopOsuLinks.Discover().Any(app => app.Id == id) ||
            DesktopOsuLinks.Resolve("../" + id) is not null)
            throw new InvalidOperationException("GIO did not resolve a valid desktop entry.");
        new OsuLinkPreferences { TargetId = id }.Save();
        DesktopOsuLinks.Bind();
        if (!DesktopOsuLinks.IsDefault) throw new InvalidOperationException("Failed to register the osu scheme.");
        DesktopOsuLinks.Forward(link);
        string receipt = Path.Combine(home, "forwarded");
        for (int i = 0; i < 100 && (!File.Exists(receipt) || File.ReadAllText(receipt) != link); i++) await Task.Delay(20);
        if (File.ReadAllText(receipt) != link) throw new InvalidOperationException("Incorrect forwarded link.");
        DesktopOsuLinks.ClearBinding(id);
        if (DesktopOsuLinks.IsDefault || !File.ReadAllText(Path.Combine(config, "mimeapps.list")).Contains("x-scheme-handler/osu=" + id))
            throw new InvalidOperationException("The fallback did not regain the osu scheme.");
        Console.WriteLine("PASS GIO scheme discovery, binding, forwarding and restoration");
    }
}
#endif
