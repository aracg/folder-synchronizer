using FolderSynchronizer.App.Sync;

namespace FolderSynchronizer.IntegrationTests;

[TestFixture]
public class SyncEngineTests
{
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

        var engine = new SyncEngine();
        engine.Sync(source.RootPath, replica.RootPath);
        DirectoryAssert.AssertDirectoriesMatch(source.RootPath, replica.RootPath);
    }
}
