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

    public SyncResult Sync(string sourcePath, string replicaPath, CancellationToken ct = default)
    {
        _logger.LogInformation("Starting sync: {Source} -> {Replica}", sourcePath, replicaPath);
        _logger.LogInformation("Computing diff...");
        var operations = _differ.ComputeDiff(sourcePath, replicaPath);
        _logger.LogInformation("Executing operations...");
        var errors = _executor.Execute(operations, ct);

        var result = new SyncResult
        {
            FilesCopied = operations.Count(o => o.Type == OperationType.CopyFile),
            DirsCreated = operations.Count(o => o.Type == OperationType.CreateDirectory),
            FilesDeleted = operations.Count(o => o.Type == OperationType.DeleteFile),
            DirsDeleted = operations.Count(o => o.Type == OperationType.DeleteDirectory),
            Errors = errors,
        };

        return result;
    }
}
