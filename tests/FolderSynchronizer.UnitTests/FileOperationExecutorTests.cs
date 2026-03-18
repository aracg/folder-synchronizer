using FluentAssertions;
using FolderSynchronizer.App.Configuration;
using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging.Abstractions;
using Testably.Abstractions.Testing;

namespace FolderSynchronizer.UnitTests;

[TestFixture]
public class FileOperationExecutorTests
{
    private MockFileSystem _fs = null!;

    private static readonly string Root = Path.GetPathRoot(Path.GetTempPath()) ?? "/";
    private static readonly string Source = Path.Combine(Root, "source");
    private static readonly string Replica = Path.Combine(Root, "replica");

    [SetUp]
    public void SetUp()
    {
        _fs = new MockFileSystem();
        _fs.Directory.CreateDirectory(Source);
        _fs.Directory.CreateDirectory(Replica);
    }

    private FileOperationExecutor CreateExecutor(ErrorMode errorMode) =>
        new(_fs, NullLogger<FileOperationExecutor>.Instance, errorMode);

    [Test]
    public void ContinueOnError_IoException_LoggedAndCounted()
    {
        var executor = CreateExecutor(ErrorMode.ContinueOnError);
        var ops = new List<SyncOperation>
        {
            new(OperationType.CopyFile, "missing.txt",
                Path.Combine(Source, "missing.txt"),
                Path.Combine(Replica, "missing.txt"),
                IsDirectory: false),
        };

        var errors = executor.Execute(ops);

        errors.Should().Be(1);
    }

    [Test]
    public void QuitOnError_IoException_Propagates()
    {
        var executor = CreateExecutor(ErrorMode.QuitOnError);
        var ops = new List<SyncOperation>
        {
            new(OperationType.CopyFile, "missing.txt",
                Path.Combine(Source, "missing.txt"),
                Path.Combine(Replica, "missing.txt"),
                IsDirectory: false),
        };

        var act = () => executor.Execute(ops);

        act.Should().Throw<IOException>();
    }

    [Test]
    public void ContinueOnError_MixedOperations_SuccessfulOnesExecuted_FailureCounted()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "good.txt"), "content");
        var executor = CreateExecutor(ErrorMode.ContinueOnError);

        var ops = new List<SyncOperation>
        {
            new(OperationType.CopyFile, "good.txt",
                Path.Combine(Source, "good.txt"),
                Path.Combine(Replica, "good.txt"),
                IsDirectory: false),
            new(OperationType.CopyFile, "missing.txt",
                Path.Combine(Source, "missing.txt"),
                Path.Combine(Replica, "missing.txt"),
                IsDirectory: false),
            new(OperationType.CreateDirectory, "newdir",
                Path.Combine(Source, "newdir"),
                Path.Combine(Replica, "newdir"),
                IsDirectory: true),
        };

        var errors = executor.Execute(ops);

        errors.Should().Be(1);
        _fs.File.Exists(Path.Combine(Replica, "good.txt")).Should().BeTrue();
        _fs.Directory.Exists(Path.Combine(Replica, "newdir")).Should().BeTrue();
    }


    [Test]
    public void CopyFile_ReadOnlySource_ClearsReadOnlyOnTarget()
    {
        var sourcePath = Path.Combine(Source, "readonly.txt");
        _fs.File.WriteAllText(sourcePath, "content");
        _fs.File.SetAttributes(sourcePath, FileAttributes.ReadOnly);

        var executor = CreateExecutor(ErrorMode.QuitOnError);
        var ops = new List<SyncOperation>
        {
            new(OperationType.CopyFile, "readonly.txt",
                sourcePath,
                Path.Combine(Replica, "readonly.txt"),
                IsDirectory: false),
        };

        executor.Execute(ops);

        var targetAttrs = _fs.File.GetAttributes(Path.Combine(Replica, "readonly.txt"));
        targetAttrs.HasFlag(FileAttributes.ReadOnly).Should().BeFalse();
    }

    [Test]
    public void Execute_CancelledToken_ThrowsBeforeExecutingOperations()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "a.txt"), "content");
        var executor = CreateExecutor(ErrorMode.ContinueOnError);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var ops = new List<SyncOperation>
        {
            new(OperationType.CopyFile, "a.txt",
                Path.Combine(Source, "a.txt"),
                Path.Combine(Replica, "a.txt"),
                IsDirectory: false),
        };

        var act = () => executor.Execute(ops, cts.Token);

        act.Should().Throw<OperationCanceledException>();
        _fs.File.Exists(Path.Combine(Replica, "a.txt")).Should().BeFalse();
    }

    [Test]
    public void Execute_AllOperationTypes_AppliedSuccessfully()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "new.txt"), "content");
        _fs.File.WriteAllText(Path.Combine(Replica, "stale.txt"), "old");
        _fs.Directory.CreateDirectory(Path.Combine(Replica, "old-dir"));

        var executor = CreateExecutor(ErrorMode.QuitOnError);
        var ops = new List<SyncOperation>
        {
            new(OperationType.CreateDirectory, "sub",
                Path.Combine(Source, "sub"),
                Path.Combine(Replica, "sub"),
                IsDirectory: true),
            new(OperationType.CopyFile, "new.txt",
                Path.Combine(Source, "new.txt"),
                Path.Combine(Replica, "new.txt"),
                IsDirectory: false),
            new(OperationType.DeleteFile, "stale.txt",
                null,
                Path.Combine(Replica, "stale.txt"),
                IsDirectory: false),
            new(OperationType.DeleteDirectory, "old-dir",
                null,
                Path.Combine(Replica, "old-dir"),
                IsDirectory: true),
        };

        var errors = executor.Execute(ops);

        errors.Should().Be(0);
        _fs.Directory.Exists(Path.Combine(Replica, "sub")).Should().BeTrue();
        _fs.File.Exists(Path.Combine(Replica, "new.txt")).Should().BeTrue();
        _fs.File.ReadAllText(Path.Combine(Replica, "new.txt")).Should().Be("content");
        _fs.File.Exists(Path.Combine(Replica, "stale.txt")).Should().BeFalse();
        _fs.Directory.Exists(Path.Combine(Replica, "old-dir")).Should().BeFalse();
    }
}
