using System.IO.Abstractions;

namespace FolderSynchronizer.App.Configuration;

public class OptionsValidator
{
    private readonly IFileSystem _fileSystem;

    public OptionsValidator(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public ValidationResult Validate(SyncOptions options)
    {
        if (options.SyncIntervalSeconds <= 0)
            return ValidationResult.Failure("Sync interval must be a positive number of seconds");

        var sourceFull = _fileSystem.Path.GetFullPath(options.SourcePath);
        var replicaFull = _fileSystem.Path.GetFullPath(options.ReplicaPath);

        if (!_fileSystem.Directory.Exists(sourceFull))
            return ValidationResult.Failure($"Source directory does not exist: {sourceFull}");

        if (!_fileSystem.Directory.Exists(replicaFull))
            return ValidationResult.Failure($"Replica directory does not exist: {replicaFull}");

        if (PathsAreEqual(sourceFull, replicaFull))
            return ValidationResult.Failure("Source and replica paths must be different");

        if (IsSubdirectoryOf(replicaFull, sourceFull))
            return ValidationResult.Failure("Replica cannot be a subdirectory of source");

        if (IsSubdirectoryOf(sourceFull, replicaFull))
            return ValidationResult.Failure("Source cannot be a subdirectory of replica");

        var logFull = _fileSystem.Path.GetFullPath(options.LogFilePath);

        if (IsInsideDirectory(logFull, sourceFull))
            return ValidationResult.Failure("Log file cannot be inside the source directory");

        if (IsInsideDirectory(logFull, replicaFull))
            return ValidationResult.Failure("Log file cannot be inside the replica directory");

        if (!IsDirectoryWritable(replicaFull))
            return ValidationResult.Failure($"Replica directory is not writable: {replicaFull}");

        return ValidationResult.Success();
    }

    private bool IsDirectoryWritable(string directoryPath)
    {
        var probeFile = _fileSystem.Path.Combine(directoryPath, $".foldersync-write-test-{Guid.NewGuid():N}");
        try
        {
            _fileSystem.File.Create(probeFile).Dispose();
            _fileSystem.File.Delete(probeFile);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    private bool PathsAreEqual(string a, string b)
    {
        return string.Equals(
            NormalizePath(a),
            NormalizePath(b),
            PathComparison.Comparison);
    }

    private bool IsSubdirectoryOf(string candidate, string parent)
    {
        var normalizedCandidate = NormalizePath(candidate);
        var normalizedParent = NormalizePath(parent) + _fileSystem.Path.DirectorySeparatorChar;

        return normalizedCandidate.StartsWith(normalizedParent, PathComparison.Comparison);
    }

    private bool IsInsideDirectory(string filePath, string directoryPath)
    {
        var normalizedFileDir = NormalizePath(_fileSystem.Path.GetDirectoryName(filePath) ?? filePath);
        var normalizedDir = NormalizePath(directoryPath);

        return PathsAreEqual(normalizedFileDir, normalizedDir) ||
               IsSubdirectoryOf(normalizedFileDir, normalizedDir);
    }

    private string NormalizePath(string path)
    {
        return _fileSystem.Path.GetFullPath(path)
            .TrimEnd(_fileSystem.Path.DirectorySeparatorChar, _fileSystem.Path.AltDirectorySeparatorChar);
    }
}
