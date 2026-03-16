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
}
