using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Core;

public sealed class LibrarySetDeletion
{
    private readonly LibraryDatabase database;
    private readonly string workspace;
    private readonly IReadOnlyList<(string Path, string Hash)> files;
    public LibraryMap Map { get; }
    public int Count => files.Count;

    internal LibrarySetDeletion(LibraryDatabase database, string workspace, LibraryMap map, IReadOnlyList<(string Path, string Hash)> files)
    {
        this.database = database;
        this.workspace = workspace;
        Map = map;
        this.files = files;
    }

    public void Recycle(Action<IReadOnlyList<string>> recycle)
    {
        lock (WorkspaceProject.Gate)
        {
            // Export targets can be owned even when the source folder has no project card.
            var owner = WorkspaceAssociations.Claims(workspace).FirstOrDefault(c =>
                WorkspaceSynchronization.Paths.Equals(Path.GetDirectoryName(c.Target), Map.Directory));
            if (owner is not null) throw new InvalidOperationException(L.Get("library.sourceAlreadyLinked", owner.Project));
            if (!files.SequenceEqual(database.PrepareSetDeletion(Map).files))
                throw new IOException(L.Get("library.setChanged"));
            recycle(files.Select(f => f.Path).ToArray());
        }
    }
}
