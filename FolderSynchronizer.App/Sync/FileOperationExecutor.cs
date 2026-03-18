using System.IO.Abstractions;
using FolderSynchronizer.App.Configuration;
using Microsoft.Extensions.Logging;

namespace FolderSynchronizer.App.Sync;

public class FileOperationExecutor
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<FileOperationExecutor> _logger;
    private readonly ErrorMode _errorMode;

    public FileOperationExecutor(IFileSystem fileSystem, ILogger<FileOperationExecutor> logger, ErrorMode errorMode)
    {
        _fileSystem = fileSystem;
        _logger = logger;
        _errorMode = errorMode;
    }

    public int Execute(IReadOnlyList<SyncOperation> operations, CancellationToken ct = default)
    {
        int errorCount = 0;

        foreach (var op in operations)
        {
            ct.ThrowIfCancellationRequested();

            try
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
            catch (Exception ex) when (
                _errorMode == ErrorMode.ContinueOnError
                && ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Failed to execute {Type} on {Path}", op.Type, op.RelativePath);
                errorCount++;
            }
        }

        return errorCount;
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
        // all files copied by synchronizer need to have readonly attribute cleared (so that synchronizer can overwrite them if needed)
        // if something else applied read-only, copy will log error or throw
        var attrs = _fileSystem.File.GetAttributes(op.TargetFullPath);
        if (attrs.HasFlag(FileAttributes.ReadOnly))
            _fileSystem.File.SetAttributes(op.TargetFullPath, attrs & ~FileAttributes.ReadOnly);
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
