using Microsoft.Extensions.Logging;

namespace FolderSynchronizer.App.Sync;

public class FileOperationExecutor
{
    private readonly ILogger<FileOperationExecutor> _logger;

    public FileOperationExecutor(ILogger<FileOperationExecutor> logger)
    {
        _logger = logger;
    }

    // TODO: update - sync file attributes, compare before copy, add tests
    // TODO: consider scenarios if something changes on source / replica during the sync
    // TODO: consider locked files
    // TODO: consider performance
    public void Execute(IReadOnlyList<SyncOperation> operations)
    {
        foreach (var op in operations)
        {
            switch (op.Type)
            {
                case OperationType.CreateDirectory:
                    CreateDirectory(op);
                    break;
                case OperationType.CopyFile:
                    CopyFile(op);
                    break;
                case OperationType.DeleteFile:
                    DeleteFile(op);
                    break;
                case OperationType.DeleteDirectory:
                    DeleteDirectory(op);
                    break;
                default:
                    throw new InvalidOperationException($"Invalid operation type: {op.Type}");
            }
        }
    }

    private void CreateDirectory(SyncOperation op)
    {
        _logger.LogInformation("CREATE DIR  {Path}", op.RelativePath);
        Directory.CreateDirectory(op.TargetFullPath);
    }

    private void CopyFile(SyncOperation op)
    {
        _logger.LogInformation("COPY FILE   {Path}", op.RelativePath);

        var targetDir = Path.GetDirectoryName(op.TargetFullPath);
        if (targetDir is not null)
            Directory.CreateDirectory(targetDir);

        File.Copy(op.SourceFullPath!, op.TargetFullPath, overwrite: true);

        var sourceInfo = new FileInfo(op.SourceFullPath!);
        File.SetLastWriteTimeUtc(op.TargetFullPath, sourceInfo.LastWriteTimeUtc);
    }

    private void DeleteFile(SyncOperation op)
    {
        _logger.LogInformation("DELETE FILE  {Path}", op.RelativePath);
        File.Delete(op.TargetFullPath);
    }

    private void DeleteDirectory(SyncOperation op)
    {
        _logger.LogInformation("DELETE DIR   {Path}", op.RelativePath);
        if (Directory.Exists(op.TargetFullPath))
            Directory.Delete(op.TargetFullPath, recursive: true);
    }
}
