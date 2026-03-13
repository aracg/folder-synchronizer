using System.IO.Abstractions;
using System.Security.Cryptography;

namespace FolderSynchronizer.App.Sync;

public class FileDiffer
{
    private readonly IFileSystem _fileSystem;
    private readonly StringComparer _pathComparer;

    public FileDiffer(IFileSystem fileSystem, StringComparer pathComparer)
    {
        _fileSystem = fileSystem;
        _pathComparer = pathComparer;
    }

    public List<SyncOperation> ComputeDiff(string sourcePath, string replicaPath)
    {
        var (sourceFiles, sourceDirs) = EnumerateFileSystem(sourcePath);
        var (replicaFiles, replicaDirs) = EnumerateFileSystem(replicaPath);

        var replicaDirSet = replicaDirs.ToHashSet(_pathComparer);
        var sourceDirSet = sourceDirs.ToHashSet(_pathComparer);

        var operations = new List<SyncOperation>();

        foreach (var dir in sourceDirs)
        {
            if (!replicaDirSet.Contains(dir))
            {
                operations.Add(new SyncOperation(
                    OperationType.CreateDirectory,
                    dir,
                    SourceFullPath: _fileSystem.Path.Combine(sourcePath, dir),
                    TargetFullPath: _fileSystem.Path.Combine(replicaPath, dir),
                    IsDirectory: true));
            }
        }

        foreach (var file in sourceFiles)
        {
            var sourceFullPath = _fileSystem.Path.Combine(sourcePath, file);
            var replicaFullPath = _fileSystem.Path.Combine(replicaPath, file);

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

        foreach (var file in replicaFiles)
        {
            if (!sourceFiles.Contains(file))
            {
                operations.Add(new SyncOperation(
                    OperationType.DeleteFile,
                    file,
                    SourceFullPath: null,
                    TargetFullPath: _fileSystem.Path.Combine(replicaPath, file),
                    IsDirectory: false));
            }
        }

        // Children before parents
        foreach (var dir in replicaDirs.AsEnumerable().Reverse())
        {
            if (!sourceDirSet.Contains(dir))
            {
                operations.Add(new SyncOperation(
                    OperationType.DeleteDirectory,
                    dir,
                    SourceFullPath: null,
                    TargetFullPath: _fileSystem.Path.Combine(replicaPath, dir),
                    IsDirectory: true));
            }
        }

        return operations;
    }

    private bool FilesDiffer(string sourceFile, string replicaFile)
    {
        var sourceInfo = _fileSystem.FileInfo.New(sourceFile);
        var replicaInfo = _fileSystem.FileInfo.New(replicaFile);

        if (sourceInfo.Length != replicaInfo.Length)
            return true;

        if (sourceInfo.LastWriteTimeUtc != replicaInfo.LastWriteTimeUtc)
            return true;

        // TODO use streaming in compare
        var sourceContent = _fileSystem.File.ReadAllBytes(sourceFile);
        var replicaContent = _fileSystem.File.ReadAllBytes(replicaFile);

        return !sourceContent.SequenceEqual(replicaContent);
    }

    private (HashSet<string> Files, List<string> DirectoriesByDepth) EnumerateFileSystem(string rootPath)
    {
        var files = new HashSet<string>(_pathComparer);
        var directories = new List<string>();

        if (_fileSystem.Directory.Exists(rootPath))
        {
            WalkDirectory(_fileSystem.DirectoryInfo.New(rootPath), rootPath, files, directories);
            directories = directories
                .OrderBy(d => d.Count(c => c == _fileSystem.Path.DirectorySeparatorChar))
                .ThenBy(d => d, _pathComparer)
                .ToList();
        }

        return (files, directories);
    }

    private void WalkDirectory(IDirectoryInfo directory, string rootPath,
        HashSet<string> files, List<string> directories)
    {
        foreach (var subDir in directory.GetDirectories())
        {
            if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                continue;

            directories.Add(_fileSystem.Path.GetRelativePath(rootPath, subDir.FullName));
            WalkDirectory(subDir, rootPath, files, directories);
        }

        foreach (var file in directory.GetFiles())
        {
            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                continue;

            files.Add(_fileSystem.Path.GetRelativePath(rootPath, file.FullName));
        }
    }
}
