namespace FolderSynchronizer.App.Sync;

public interface ISyncEngine
{
    void Sync(string sourcePath, string replicaPath);
}
