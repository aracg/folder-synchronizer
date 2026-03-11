namespace FolderSynchronizer.App.Sync;

public enum OperationType
{
    CreateDirectory,
    CopyFile,
    DeleteFile,
    DeleteDirectory,
}

public record SyncOperation(
    OperationType Type,
    string RelativePath,
    string? SourceFullPath, // null when not in source
    string TargetFullPath,
    bool IsDirectory);
