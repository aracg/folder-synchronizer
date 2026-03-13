using System.IO.Abstractions;
using Microsoft.Extensions.Logging;

namespace FolderSynchronizer.App.Sync;

public class FileOperationExecutor
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<FileOperationExecutor> _logger;

    public FileOperationExecutor(IFileSystem fileSystem, ILogger<FileOperationExecutor> logger)
    {
        _fileSystem = fileSystem;
        _logger = logger;
    }

    // TODO: consider scenarios if something changes on source / replica during the sync
    // TODO: consider locked files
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
        _fileSystem.Directory.CreateDirectory(op.TargetFullPath);
    }

    private void CopyFile(SyncOperation op)
    {
        _logger.LogInformation("COPY FILE   {Path}", op.RelativePath);

        var targetDir = Path.GetDirectoryName(op.TargetFullPath);
        if (targetDir is not null)
            _fileSystem.Directory.CreateDirectory(targetDir);

        _fileSystem.File.Copy(op.SourceFullPath!, op.TargetFullPath, overwrite: true);

        var sourceInfo = _fileSystem.FileInfo.New(op.SourceFullPath!);
        _fileSystem.File.SetLastWriteTimeUtc(op.TargetFullPath, sourceInfo.LastWriteTimeUtc);
    }

    private void DeleteFile(SyncOperation op)
    {
        _logger.LogInformation("DELETE FILE  {Path}", op.RelativePath);
        _fileSystem.File.Delete(op.TargetFullPath);
    }

    private void DeleteDirectory(SyncOperation op)
    {
        _logger.LogInformation("DELETE DIR   {Path}", op.RelativePath);
        if (_fileSystem.Directory.Exists(op.TargetFullPath))
            _fileSystem.Directory.Delete(op.TargetFullPath, recursive: true);
    }
}
