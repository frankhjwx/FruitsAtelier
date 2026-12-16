using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    internal Action<IReadOnlyList<string>> RecycleLibraryFiles { get; set; } = Platform.SystemTrash.Recycle;
    private LibraryMap? deletingLibrarySet;
    private Task<LibrarySetDeletion>? libraryDeleteCheck;
    private Task? libraryRecycleTask;

    private void ConfirmLibrarySetDeletion(LibraryMap map)
    {
        if (DiscardConfirmationVisible || map.ProjectPath is not null) return;
        string workspace = LibrarySettings.Workspace, songs = LibrarySettings.Songs;
        var database = indexedWorkspace == workspace && indexedSongs == songs ? libraryDatabase : null;
        deletingLibrarySet = map;
        libraryDeleteCheck = Task.Run(() => (database ?? new LibraryDatabase(workspace, songs)).PrepareSetDeletion(map));
        ShowDiscardConfirmation(answer =>
        {
            if (answer == 7 && libraryDeleteCheck is { IsCompletedSuccessfully: true } check)
                libraryRecycleTask = Task.Run(() => check.Result.Recycle(RecycleLibraryFiles));
            else deletingLibrarySet = null;
            libraryDeleteCheck = null;
        });
    }

    private void PumpLibrarySetDeletion()
    {
        if (deletingLibrarySet is not { } map) return;
        if (libraryDeleteCheck is { IsFaulted: true } check)
        {
            AnswerDiscard(2);
            // A cached card can outlive its source. Reconcile it before offering any file operation.
            var error = check.Exception!.InnerException!;
            if (error is not (FileNotFoundException or DirectoryNotFoundException)) ShowError(L.Reformat(error.Message));
        }
        else if (libraryRecycleTask is { IsCompleted: true } task)
        {
            deletingLibrarySet = null;
            libraryRecycleTask = null;
            try { task.GetAwaiter().GetResult(); }
            catch (Exception error) { ShowError(L.Reformat(error.Message)); }
        }
        else return;

        // The system may have recycled only part of a set before reporting an error.
        libraryPendingDirectories.Add(map.Directory);
        PumpPendingLibraryScan();
    }

    private void DrawLibrarySetDeletion(ICanvas c)
    {
        var map = deletingLibrarySet!;
        float w = Math.Min(640, width - 32), x = (width - w) / 2, content = w - 48;
        string[] directory = WrapDiagnosticPreview(c, [map.Directory], 13, content, maximumLines: 5);
        if (directory[^1] == "…") directory[^1] += Path.DirectorySeparatorChar + Path.GetFileName(map.Directory);
        float h = 220 + directory.Length * 19, y = (height - h) / 2;
        c.Fill(new(0, 0, width, height), Background, opacity: .65f);
        c.Fill(new(x, y, w, h), Panel, 8);
        c.Stroke(new(x, y, w, h), Accent, 2, 8);
        c.Text(L.Get("library.deleteSetPrompt"), x + 24, y + 22, 16, Foreground, content, true);
        c.Text(DisplayMetadata(map.Title, map.TitleUnicode), x + 24, y + 60, 15, Foreground, content, true);
        for (int i = 0; i < directory.Length; i++)
            c.Text(directory[i], x + 24, y + 86 + i * 19, 13, Muted, content);
        bool ready = libraryDeleteCheck is { IsCompletedSuccessfully: true };
        string help = ready ? L.Get("library.deleteSetHelp", libraryDeleteCheck!.Result.Count)
            : L.Get(libraryRecycleTask is null ? "sync.checking" : "library.recycleSet");
        c.Text(help, x + 24, y + h - 110, 13, Foreground, content);
        float buttonWidth = (content - 16) / 2;
        Button(c, new(x + 24, y + h - 64, buttonWidth, 40), L.Get("mac.cancel"), () => AnswerDiscard(2), true, libraryRecycleTask is null);
        Button(c, new(x + w / 2 + 8, y + h - 64, buttonWidth, 40), L.Get("library.recycleSet"), () => AnswerDiscard(7), enabled: ready);
    }
}
