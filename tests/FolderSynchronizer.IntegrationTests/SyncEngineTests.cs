using System.IO.Abstractions;
using FluentAssertions;
using FluentAssertions.Execution;
using FolderSynchronizer.App;
using FolderSynchronizer.App.Configuration;
using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging.Abstractions;

namespace FolderSynchronizer.IntegrationTests;

[TestFixture]
public class SyncEngineTests
{
    private SyncEngine CreateEngine(FileCompareMode compareMode = FileCompareMode.Timestamp)
    {
        var fileSystem = new FileSystem();
        var differ = new FileDiffer(fileSystem, PathComparison.Comparer, compareMode);
        var executor = new FileOperationExecutor(fileSystem, NullLogger<FileOperationExecutor>.Instance, ErrorMode.ContinueOnError);
        return new SyncEngine(differ, executor, NullLogger<SyncEngine>.Instance);
    }

    [Test]
    public void Sync_PopulatedSource_EmptyReplica_CopiesEverything()
    {
        using var source = CreateBasicStructure();

        using var replica = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }

    [Test]
    public void Sync_EmptySource_PopulatedReplica_RemovesEverything()
    {
        using var replica = CreateBasicStructure();

        using var source = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }

    private static TestDirectory CreateBasicStructure()
    {
        return TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["file1.txt"] = "my hovercraft is full of eeels",
            ["docs/readme.md"] = "Lorem Ipsum",
            ["docs/notes/todo.txt"] = "investigate bug #1",
            ["empty-dir/"] = null,
        });
    }

    [Test]
    public void Sync_ReplicaHasExtraFiles_ExtrasDeleted()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["keep.txt"] = "Should stay",
        });

        using var replica = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["keep.txt"] = "Should stay",
            ["stale.txt"] = "to be removed",
            ["old-dir/orphan.txt"] = "also to be removed",
        });

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }

    [Test]
    public void Sync_BinaryFile_Succeeds()
    {
        using var source = TestDirectory.CreateEmpty();
        using var replica = TestDirectory.CreateEmpty();
        var content = new byte[2000];
        new Random(1).NextBytes(content);
        File.WriteAllBytes(Path.Combine(source.RootPath, "file.bin"), content);

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);

        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }

    [Test]
    public void Sync_ModifiedFilesInSource_OverwrittenInReplica_TimestampMode()
    {
        var directories = CreateStructureWithModifiedContent();
        using var source = directories.source;
        using var replica = directories.replica;

        // ensure timestamps are set up correctly ('unchanged.txt' - the same, data.txt - different)
        var unchangedTimestamp = File.GetLastWriteTimeUtc(Path.Combine(source.RootPath, "unchanged.txt"));
        File.SetLastWriteTimeUtc(Path.Combine(replica.RootPath, "unchanged.txt"), unchangedTimestamp);

        var dataTimestamp = File.GetLastWriteTimeUtc(Path.Combine(source.RootPath, "data.txt"));
        File.SetLastWriteTimeUtc(Path.Combine(replica.RootPath, "data.txt"), dataTimestamp.AddMinutes(-1));

        var engine = CreateEngine();
        var result = engine.Sync(source.RootPath, replica.RootPath);

        File.ReadAllText(Path.Combine(replica.RootPath, "data.txt")).Should().Be("version 2");
        File.ReadAllText(Path.Combine(replica.RootPath, "unchanged.txt")).Should().Be("same content");

        result.Should().Be(new SyncResult()
        {
            FilesCopied = 1,
            FilesDeleted = 0,
            DirsCreated = 0,
            DirsDeleted = 0,
            Errors = 0,
        }, "one file should be copied");        
    }

    [Test]
    public void Sync_ModifiedFilesInSource_OverwrittenInReplica_ContentMode()
    {
        var directories = CreateStructureWithModifiedContent();
        using var source = directories.source;
        using var replica = directories.replica;
        var engine = CreateEngine(FileCompareMode.Content);
        var result = engine.Sync(source.RootPath, replica.RootPath);

        // ensure timestamps are the same to verify content inspection)
        var unchangedTimestamp = File.GetLastWriteTimeUtc(Path.Combine(source.RootPath, "unchanged.txt"));
        File.SetLastWriteTimeUtc(Path.Combine(replica.RootPath, "unchanged.txt"), unchangedTimestamp);

        var dataTimestamp = File.GetLastWriteTimeUtc(Path.Combine(source.RootPath, "data.txt"));
        File.SetLastWriteTimeUtc(Path.Combine(replica.RootPath, "data.txt"), dataTimestamp);

        File.ReadAllText(Path.Combine(replica.RootPath, "data.txt")).Should().Be("version 2");
        File.ReadAllText(Path.Combine(replica.RootPath, "unchanged.txt")).Should().Be("same content");

        result.Should().Be(new SyncResult()
        {
            FilesCopied = 1,
            FilesDeleted = 0,
            DirsCreated = 0,
            DirsDeleted = 0,
            Errors = 0,
        }, "one file should be copied");
    }

    private static (TestDirectory source, TestDirectory replica) CreateStructureWithModifiedContent()
    {
        return (
            TestDirectory.CreateWithStructure(new Dictionary<string, string?>
            {
                ["data.txt"] = "version 2",
                ["unchanged.txt"] = "same content",
            }), TestDirectory.CreateWithStructure(new Dictionary<string, string?>
            {
                ["data.txt"] = "version 1",
                ["unchanged.txt"] = "same content",
            }));
    }

    [Test]
    public void Sync_DeeplyNestedStructure_FullyReplicated()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["a/b/c/d/deep.txt"] = "deep file",
            ["a/b/c/d/e/"] = null,
            ["a/sibling.txt"] = "shallow file",
        });

        using var replica = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }

    [Test]
    public void Sync_SecondRunOnUnchangedState_IsNoOp()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["file.txt"] = "stable content",
            ["sub/nested.txt"] = "also stable",
        });

        using var replica = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        // initial sync
        engine.Sync(source.RootPath, replica.RootPath);
        // re-sync
        var result = engine.Sync(source.RootPath, replica.RootPath);

        result.Should().Be(new SyncResult(), "sync on unchanged data should be a no-op");
    }

    [Test]
    public void Sync_ModifiedReadOnlyFileInSource_OverwrittenInReplica()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["file.txt"] = "content",
        });

        using var replica = TestDirectory.CreateEmpty();
        File.SetAttributes(Path.Combine(source.RootPath, "file.txt"), FileAttributes.ReadOnly);
        var engine = CreateEngine();
        // initial sync
        engine.Sync(source.RootPath, replica.RootPath);
        // modify content
        File.SetAttributes(Path.Combine(source.RootPath, "file.txt"), FileAttributes.Normal);
        File.WriteAllText(Path.Combine(source.RootPath, "file.txt"), "modified content");
        File.SetAttributes(Path.Combine(source.RootPath, "file.txt"), FileAttributes.ReadOnly);
        //re-sync
        var result = engine.Sync(source.RootPath, replica.RootPath);
        result.Should().Be(new SyncResult()
        {
            FilesCopied = 1,
            FilesDeleted = 0,
            DirsCreated = 0,
            DirsDeleted = 0,
            Errors = 0,
        }, "one file should be copied");
        File.SetAttributes(Path.Combine(source.RootPath, "file.txt"), FileAttributes.Normal);
    }

    [Test]
    public void Sync_DeletedSubdirectoryInSource_RemovedFromReplica()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["keep/file.txt"] = "stays",
            ["remove-me/a.txt"] = "will be deleted",
            ["remove-me/sub/b.txt"] = "also deleted",
        });

        using var replica = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);

        // delete the subdirectory from source
        Directory.Delete(Path.Combine(source.RootPath, "remove-me"), recursive: true);

        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);

        Directory.Exists(Path.Combine(replica.RootPath, "remove-me")).Should().BeFalse();
    }
}
