namespace FolderSynchronizer.App.Sync;

public record SyncResult
{
    public int FilesCopied { get; init; }
    public int DirsCreated { get; init; }
    public int FilesDeleted { get; init; }
    public int DirsDeleted { get; init; }
    public int Errors { get; init; }
}
