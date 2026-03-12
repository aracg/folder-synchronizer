namespace FolderSynchronizer.App.Configuration;

public class OptionsValidator
{
    public ValidationResult Validate(SyncOptions options)
    {
        if (options.SyncIntervalSeconds <= 0)
            return ValidationResult.Failure("Sync interval must be a positive number of seconds");

        var sourceFull = Path.GetFullPath(options.SourcePath);
        var replicaFull = Path.GetFullPath(options.ReplicaPath);

        if (!Directory.Exists(sourceFull))
            return ValidationResult.Failure($"Source directory does not exist: {sourceFull}");

        if (!Directory.Exists(replicaFull))
            return ValidationResult.Failure($"Replica directory does not exist: {replicaFull}");

        if (PathsAreEqual(sourceFull, replicaFull))
            return ValidationResult.Failure("Source and replica paths must be different");

        if (IsSubdirectoryOf(replicaFull, sourceFull))
            return ValidationResult.Failure("Replica cannot be a subdirectory of source");

        if (IsSubdirectoryOf(sourceFull, replicaFull))
            return ValidationResult.Failure("Source cannot be a subdirectory of replica");

        var logFull = Path.GetFullPath(options.LogFilePath);

        if (IsInsideDirectory(logFull, sourceFull))
            return ValidationResult.Failure("Log file cannot be inside the source directory");

        if (IsInsideDirectory(logFull, replicaFull))
            return ValidationResult.Failure("Log file cannot be inside the replica directory");

        return ValidationResult.Success();
    }

    private static bool PathsAreEqual(string a, string b)
    {
        return string.Equals(
            NormalizePath(a),
            NormalizePath(b),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSubdirectoryOf(string candidate, string parent)
    {
        var normalizedCandidate = NormalizePath(candidate);
        var normalizedParent = NormalizePath(parent) + Path.DirectorySeparatorChar;

        return normalizedCandidate.StartsWith(normalizedParent, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInsideDirectory(string filePath, string directoryPath)
    {
        var normalizedFile = NormalizePath(Path.GetDirectoryName(filePath) ?? filePath);
        var normalizedDir = NormalizePath(directoryPath);

        return normalizedFile.StartsWith(normalizedDir, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}