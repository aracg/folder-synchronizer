namespace FolderSynchronizer.App.Configuration;

public record SyncOptions
{
    public required string SourcePath { get; init; }
    public required string ReplicaPath { get; init; }
    public required string LogFilePath { get; init; }
    public int SyncIntervalSeconds { get; init; }
    public ErrorMode ErrorMode { get; init; } = ErrorMode.ContinueOnError;
    public FileCompareMode FileCompareMode { get; init; } = FileCompareMode.Timestamp;
}
