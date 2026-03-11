using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging.Abstractions;

namespace FolderSynchronizer.IntegrationTests;

[TestFixture]
public class SyncEngineTests
{
    private SyncEngine CreateEngine()
    {
        var differ = new FileDiffer();
        var executor = new FileOperationExecutor(NullLogger<FileOperationExecutor>.Instance);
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
}
