using Avalonia.Platform.Storage;
using FruitsAtelier.Core;
using FruitsAtelier.App.Platform;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Desktop;

internal sealed partial class DesktopWindow
{
    private async Task WorkspaceSmoke(string folder)
    {
        View.ShowLibrary(); editor.Refresh(); await Task.Delay(200);
        Capture("library-unbound.png");
        string fixture = Path.Combine(folder, "library-fixture");
        string songs = Path.Combine(fixture, "Songs"), workspace = Path.Combine(fixture, "Workspace");
        Directory.CreateDirectory(songs);
        for (int i = 0; i < 6; i++)
        {
            string set = Path.Combine(songs, "Set " + i); Directory.CreateDirectory(set);
            var document = new MapDocument { Name = "Library song " + i, IsDemo = false };
            var metadata = new OsuSection { Name = "Metadata" };
            metadata.Lines.AddRange(["Title:Library song " + i, "TitleUnicode:曲库示例 " + i, "Artist:FruitsAtelier", "ArtistUnicode:水果工坊", "Creator:Mapper", "Version:Rain", "Tags:electronic piano"]);
            document.OriginalSections.Add(metadata);
            document.Fruits.Add(new Fruit { TimeMs = 1000, X = 120 });
            OsuBeatmapWriter.WriteFile(document, Path.Combine(set, "Rain.osu"));
        }
        View.LibrarySettings.Workspace = workspace; View.LibrarySettings.Songs = songs;
        View.ShowLibrary();
        View.SetLibraryFolder(true, workspace); View.SetLibraryFolder(false, songs);
        // Test scanning without changing the user's global settings.
        View.RefreshLibrary();
        for (int attempt = 0; attempt < 30; attempt++) { editor.Refresh(); await Task.Delay(50); }
        Capture("library-zh.png");
        View.KeyDown(70, true, false);
        foreach (char c in "水果 piano") View.TextInput(c);
        for (int attempt = 0; attempt < 8; attempt++) { editor.Refresh(); await Task.Delay(50); }
        Capture("library-search.png");
        var session = LibraryOperations.Open(new LibraryDatabase(workspace, songs).Search("").First(), View.LibrarySettings);
        View.LoadWorkspace(session);
        View.ShowWorkspaceExport(); editor.Refresh(); await Task.Delay(50); Capture("library-export.png");
        View.CloseLibrary();
        View.ChangeAudioPath(Path.Combine(songs, "missing.mp3")); View.SaveWorkspace();
        editor.Refresh(); await Task.Delay(50); Capture("workspace-missing-reference.png");
        void Capture(string name)
        {
            using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize((int)editor.Bounds.Width, (int)editor.Bounds.Height), new Avalonia.Vector(96, 96));
            bitmap.Render(editor); bitmap.Save(Path.Combine(folder, name));
        }
    }
    private void ConfigureLibrary(bool show, bool smokeCheck)
    {
        View.RequestPatternImport = () => RunFile(async () =>
        {
            var path = await Pick(L.Get("gallery.import"), ["*.fpt"]);
            if (path is not null) View.BeginPatternImport(path);
        });
        View.RequestPatternExport = selectedOnly => RunFile(async () =>
        {
            var path = await SavePicker(L.Get("gallery.export"), "fpt", "Patterns.fpt");
            if (path is not null) View.BeginPatternExport(path, selectedOnly);
        });
        View.RequestFazOpen = path => RunFile(async () => { if (await ConfirmDiscard()) await OpenPath(path); });
        View.RequestFazExport = complete => ExportFaz(complete);
        View.CreateRecordingSurface = (w, h) => new DesktopRecordingSurface(w, h);
        View.RequestRecordingExport = () => RunFile(async () =>
        {
            string? path = await SavePicker(L.Get("recording.export"), "mp4",
                WorkspaceProject.DifficultyFileName(View.Document, View.CurrentDifficultyName, ".mp4"));
            if (path is not null) View.BeginRecordingExport(path);
        });
        View.RequestFadExport = index => RunFile(async () =>
        {
            if (!View.PrepareFileOperation()) return;
            var difficulty = View.CaptureDifficulty(index);
            var path = await SavePicker(L.Get("fad.export"), "fad", WorkspaceProject.DifficultyFileName(difficulty.Document, difficulty.Name, ".fad"));
            if (path is not null) View.BeginFadExport(path, index);
        });
        View.RequestLibraryFazExport = (map, complete) => ExportFaz(complete, map);
        View.RequestAudioProject = path => RunFile(async () => { if (await ConfirmDiscard()) View.BeginAudioProject(path); });
        View.RequestLibraryDrop = paths => RunFile(async () =>
        {
            foreach (string skin in paths.Where(p => Path.GetExtension(p).Equals(".osk", StringComparison.OrdinalIgnoreCase)))
                View.ImportSkin(skin);
            var maps = paths.Where(p => Path.GetExtension(p).Equals(".osz", StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (string map in maps.SkipLast(1))
                await Task.Run(() => LibraryOperations.ImportPath(map, View.LibrarySettings));
            if (maps.Length > 0) await OpenPath(maps[^1]);
        });
        View.RequestSkinPreference = () => View.LibrarySettings.Save();
        View.RequestDefaultSkinArchive = () => RunFile(async () =>
        {
            var archive = await Pick(L.Get("skin.defaultArchive"), ["*.osk"]);
            if (archive is not null) View.SetDefaultSkinArchive(archive);
        });
        View.RequestOpenExternalPath = path => RunFile(() => { LibraryOperations.OpenExternalPath(path); return Task.CompletedTask; });
        string? acknowledgementsPreviewPath = Program.Arguments.Contains("--acknowledgements-preview")
            ? Path.Combine(DesktopPaths.Artifacts, "tests", "acknowledgements-preview", Guid.NewGuid().ToString("N") + ".json") : null;
        if (!smokeCheck) View.BeatmapUpdates = new(log: DesktopPaths.Log);
        View.InitializeLibrary(show, smokeCheck ? new LibrarySettings { Workspace = Path.Combine(DesktopPaths.Artifacts, DesktopPaths.CheckFolder, "startup-workspace") } : null,
            forceFirstRunSetup: Program.Arguments.Contains("--first-run-setup"), requireAcknowledgements: !smokeCheck,
            acknowledgementsPath: acknowledgementsPreviewPath);
        if (View.StartupDialogVisible)
        {
            SystemDecorations = Avalonia.Controls.SystemDecorations.None; MinWidth = 640; MinHeight = 440;
            Width = View.AcknowledgementsVisible ? 820 : 880; Height = View.AcknowledgementsVisible ? 740 : 620;
        }
        View.RequestLibraryFolder = workspace => RunFile(async () =>
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = L.Get(workspace ? "library.workspace" : "library.songs"), AllowMultiple = false });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) View.SetLibraryFolder(workspace, path);
        });
        View.RequestLibraryImport = folder => RunFile(async () =>
        {
            if (folder)
            {
                var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = L.Get("library.importFolder"), AllowMultiple = false });
                if (folders.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
                LibraryOperations.ImportFolder(path, View.LibrarySettings); View.RefreshLibrary();
            }
            else
            {
                var path = await Pick(L.Get("library.importFile"), ["*.faz", "*.fad", "*.osz", "*.osu", "*.catchproj", "*.catchdiff"]);
                if (path is not null && (FadArchive.IsPackage(path) || await ConfirmDiscard())) await OpenPath(path);
            }
        });
        View.RequestLibraryOpen = (map, selectDifficulty) => RunFile(async () =>
        {
            if (View.TryResumeLibraryProject(map, selectDifficulty)) return;
            if (!await ConfirmDiscard()) return;
            View.BeginLibraryOpen(map, () => RunFile(async () =>
            {
                await audio.LoadAsync(View.Document.AudioPath); PollAudio();
            }), selectDifficulty);
        });
        View.RequestLibraryDelete = map =>
        {
            if (map.ProjectPath is not { } project) return;
            View.ShowDeleteProjectConfirmation((confirmed, keepBackup) =>
            {
                if (confirmed) RunFile(async () =>
                {
                    await Task.Run(() => LibraryOperations.DeleteProject(project, View.LibrarySettings, keepBackup));
                    View.RefreshLibrary();
                });
            });
        };
        View.RequestLibraryOszExport = map => RunFile(async () =>
        {
            string filename = WorkspaceProject.SafeName(map.Artist + " - " + map.Title) + ".osz";
            var path = await SavePicker(L.Get("library.exportOsz"), "osz", filename);
            if (path is null) return;
            await Task.Run(() => LibraryOperations.ExportOsz(LibraryOperations.ExportProject(map), path, View.CompensateTinyDroplets));
            View.SetNotice(L.Get("library.exported", path));
        });
        View.RequestOszExport = () => RunFile(async () =>
        {
            var project = View.CaptureProject();
            var path = await SavePicker(L.Get("library.exportOsz"), "osz", WorkspaceProject.SafeName(project.Name) + ".osz");
            if (path is null) return;
            await Task.Run(() => LibraryOperations.ExportOsz(project, path, View.CompensateTinyDroplets));
            View.SetNotice(L.Get("library.exported", path));
        });
        View.RequestOsuExport = name => RunFile(async () =>
        {
            var project = View.CaptureProject();
            var document = LibraryOperations.StandaloneExportDocument(project.Difficulties[View.ActiveDifficultyIndex], name);
            string filename = WorkspaceProject.DifficultyFileName(document, name, ".osu");
            var path = await SavePicker(L.Get("library.exportFile"), "osu", filename);
            if (path is null) return;
            await Task.Run(() => OsuBeatmapWriter.WriteFile(document, path, View.CompensateTinyDroplets));
            View.CloseLibrary(); View.SetNotice(L.Get("library.exported", path));
        });
        View.RequestWorkspaceExport = (overwrite, name) => RunFile(async () =>
        {
            if (!View.PrepareFileOperation()) return;
            if ((overwrite || View.WorkspaceSession is null) && !await Save()) return;
            if (View.WorkspaceSession is null) return;
            var project = View.CaptureProject();
            var plan = WorkspaceExport.Plan(View.WorkspaceSession, project.Difficulties[View.ActiveDifficultyIndex], View.LibrarySettings.Songs, overwrite, name, View.CompensateTinyDroplets);
            await Task.Run(() => LibraryOperations.Export(View.WorkspaceSession, project, plan));
            View.LibraryExportFinished(plan); View.SetNotice(L.Get("library.exported", plan.Target));
        });
    }
    private void ExportFaz(bool complete, LibraryMap? map = null) => RunFile(async () =>
    {
        if (!View.PrepareFileOperation()) return;
        var path = await SavePicker(L.Get(complete ? "faz.exportComplete" : "faz.exportProject"), "faz", WorkspaceProject.SafeName(map?.Title ?? View.CaptureProject().Name) + ".faz");
        if (path is not null) View.BeginFazExport(path, complete, map);
    });
}
