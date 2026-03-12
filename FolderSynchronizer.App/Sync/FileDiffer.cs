using System.Security.Cryptography;

namespace FolderSynchronizer.App.Sync;

public class FileDiffer
{
    public List<SyncOperation> ComputeDiff(string sourcePath, string replicaPath)
    {
        var operations = new List<SyncOperation>();

        var sourceFiles = GetRelativeFiles(sourcePath);
        var replicaFiles = GetRelativeFiles(replicaPath);

        var sourceDirs = GetRelativeDirectoriesOrderedByDepth(sourcePath);
        var replicaDirs = GetRelativeDirectoriesOrderedByDepth(replicaPath);

        // Directories to create - parents before children
        foreach (var dir in sourceDirs)
        {
            if (!replicaDirs.Contains(dir))
            {
                operations.Add(new SyncOperation(
                    OperationType.CreateDirectory,
                    dir,
                    SourceFullPath: Path.Combine(sourcePath, dir),
                    TargetFullPath: Path.Combine(replicaPath, dir),
                    IsDirectory: true));
            }
        }

        // Files to copy (new/modified)
        foreach (var file in sourceFiles)
        {
            var sourceFullPath = Path.Combine(sourcePath, file);
            var replicaFullPath = Path.Combine(replicaPath, file);

            if (!replicaFiles.Contains(file))
            {
                operations.Add(new SyncOperation(
                    OperationType.CopyFile,
                    file,
                    sourceFullPath,
                    replicaFullPath,
                    IsDirectory: false));
            }
            else if (FilesDiffer(sourceFullPath, replicaFullPath))
            {
                operations.Add(new SyncOperation(
                    OperationType.CopyFile,
                    file,
                    sourceFullPath,
                    replicaFullPath,
                    IsDirectory: false));
            }
        }

        // Files to delete
        foreach (var file in replicaFiles)
        {
            if (!sourceFiles.Contains(file))
            {
                operations.Add(new SyncOperation(
                    OperationType.DeleteFile,
                    file,
                    SourceFullPath: null,
                    TargetFullPath: Path.Combine(replicaPath, file),
                    IsDirectory: false));
            }
        }

        // Directories to delete - children first
        foreach (var dir in replicaDirs.AsEnumerable().Reverse())
        {
            if (!sourceDirs.Contains(dir))
            {
                operations.Add(new SyncOperation(
                    OperationType.DeleteDirectory,
                    dir,
                    SourceFullPath: null,
                    TargetFullPath: Path.Combine(replicaPath, dir),
                    IsDirectory: true));
            }
        }

        return operations;
    }

    private static bool FilesDiffer(string sourceFile, string replicaFile)
    {
        var sourceInfo = new FileInfo(sourceFile);
        var replicaInfo = new FileInfo(replicaFile);

        if (sourceInfo.Length != replicaInfo.Length)
            return true;

        if (sourceInfo.LastWriteTimeUtc != replicaInfo.LastWriteTimeUtc)
            return true;

        // TODO use streaming in compare
        // Same size and timestamp -- compare content
        var sourceContent = File.ReadAllBytes(sourceFile);
        var replicaContent = File.ReadAllBytes(replicaFile);

        return ! sourceContent.SequenceEqual(replicaContent);
    }

    private static HashSet<string> GetRelativeFiles(string rootPath)
    {
        if (!Directory.Exists(rootPath))
            return new HashSet<string>(PathComparison.Comparer);

        return Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(rootPath, f))
            .ToHashSet(PathComparison.Comparer);
    }

    private static List<string> GetRelativeDirectoriesOrderedByDepth(string rootPath)
    {
        if (!Directory.Exists(rootPath))
            return new List<string>();

        return Directory.GetDirectories(rootPath, "*", SearchOption.AllDirectories)
            .Select(d => Path.GetRelativePath(rootPath, d))
            .OrderBy(d => d.Count(c => c == Path.DirectorySeparatorChar))
            .ThenBy(d => d, PathComparison.Comparer)
            .ToList();
    }
}
