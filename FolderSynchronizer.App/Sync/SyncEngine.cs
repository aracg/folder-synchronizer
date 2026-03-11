using Microsoft.Extensions.Logging;

namespace FolderSynchronizer.App.Sync;

public class SyncEngine : ISyncEngine
{
    private readonly FileDiffer _differ;
    private readonly FileOperationExecutor _executor;
    private readonly ILogger<SyncEngine> _logger;

    public SyncEngine(FileDiffer differ, FileOperationExecutor executor, ILogger<SyncEngine> logger)
    {
        _differ = differ;
        _executor = executor;
        _logger = logger;
    }

    public void Sync(string sourcePath, string replicaPath)
    {
        _logger.LogInformation("Starting sync: {Source} -> {Replica}", sourcePath, replicaPath);

        var operations = _differ.ComputeDiff(sourcePath, replicaPath);
        _executor.Execute(operations);

        var copied = operations.Count(o => o.Type == OperationType.CopyFile);
        var deleted = operations.Count(o => o.Type is OperationType.DeleteFile or OperationType.DeleteDirectory);
        var dirsCreated = operations.Count(o => o.Type == OperationType.CreateDirectory);

        _logger.LogInformation(
            "Sync complete: {Copied} file(s) copied, {DirsCreated} dir(s) created, {Deleted} item(s) deleted",
            copied, dirsCreated, deleted);
    }
}
