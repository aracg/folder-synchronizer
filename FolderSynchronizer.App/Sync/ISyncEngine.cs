namespace FolderSynchronizer.App.Sync;

public interface ISyncEngine
{
    SyncResult Sync(string sourcePath, string replicaPath, CancellationToken ct = default);
}
