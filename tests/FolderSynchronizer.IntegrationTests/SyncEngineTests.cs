using System.IO.Abstractions;
using FluentAssertions;
using FolderSynchronizer.App;
using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging.Abstractions;

namespace FolderSynchronizer.IntegrationTests;

//TODO: add tests for special characters in paths
//TODO: add tests for binary files
//TODO: add tests for handling errors (?)
[TestFixture]
public class SyncEngineTests
{
    private SyncEngine CreateEngine()
    {
        var fileSystem = new FileSystem();
        var differ = new FileDiffer(fileSystem, PathComparison.Comparer);
        var executor = new FileOperationExecutor(fileSystem, NullLogger<FileOperationExecutor>.Instance);
        return new SyncEngine(differ, executor, NullLogger<SyncEngine>.Instance);
    }

    [Test]
    public void Sync_PopulatedSource_EmptyReplica_CopiesEverything()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["file1.txt"] = "my hovercraft is full of eeels",
            ["docs/readme.md"] = "Lorem Ipsum",
            ["docs/notes/todo.txt"] = "investigate bug #1",
            ["empty-dir/"] = null,
        });

        using var replica = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }

    [Test]
    public void Sync_EmptySource_PopulatedReplica_RemovesEverything()
    {
        using var replica = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["file1.txt"] = "my hovercraft is full of eeels",
            ["docs/readme.md"] = "Lorem Ipsum",
            ["docs/notes/todo.txt"] = "investigate bug #1",
            ["empty-dir/"] = null,
        });

        using var source = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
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
    public void Sync_ModifiedFilesInSource_OverwrittenInReplica()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["data.txt"] = "version 2",
            ["unchanged.txt"] = "same content",
        });

        using var replica = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["data.txt"] = "version 1",
            ["unchanged.txt"] = "same content",
        });

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);

        File.ReadAllText(Path.Combine(replica.RootPath, "data.txt")).Should().Be("version 2");
        File.ReadAllText(Path.Combine(replica.RootPath, "unchanged.txt")).Should().Be("same content");
    }

    [Test]
    public void Sync_PreservesLastWriteTime()
    {
        using var source = TestDirectory.CreateWithStructure(new Dictionary<string, string?>
        {
            ["relevantLastWrite.txt"] = "aaa bbb ccc",
        });

        var knownTime = new DateTime(2024, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Path.Combine(source.RootPath, "relevantLastWrite.txt"), knownTime);

        using var replica = TestDirectory.CreateEmpty();

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);

        var replicaTime = File.GetLastWriteTimeUtc(Path.Combine(replica.RootPath, "relevantLastWrite.txt"));
        replicaTime.Should().Be(knownTime);
    }

    [Test]
    public void Sync_FileInSourceHasDifferentLastWriteTime_OverwrittenInReplica()
    {
        var structure = new Dictionary<string, string?>
        {
            ["relevantLastWrite.txt"] = "aaa",
        };

        using var source = TestDirectory.CreateWithStructure(structure);
        using var replica = TestDirectory.CreateWithStructure(structure);

        var currentLastWriteTime = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(Path.Combine(source.RootPath, "relevantLastWrite.txt"), currentLastWriteTime);
        File.SetLastWriteTimeUtc(Path.Combine(replica.RootPath, "relevantLastWrite.txt"), currentLastWriteTime.AddSeconds(-1));

        var engine = CreateEngine();
        engine.Sync(source.RootPath, replica.RootPath);

        var replicaTime = File.GetLastWriteTimeUtc(Path.Combine(replica.RootPath, "relevantLastWrite.txt"));
        replicaTime.Should().Be(currentLastWriteTime);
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
