namespace FolderSynchronizer.IntegrationTests;

/// <summary>
/// crates temporary directory tree for integration tests in temp folder
/// </summary>
public sealed class TestDirectory : IDisposable
{
    public static readonly string TestFolder = Path.Combine(Path.GetTempPath(), "FolderSyncTests");
    
    public string RootPath { get; }

    private TestDirectory(string path)
    {
        RootPath = path;
    }

    public static TestDirectory CreateEmpty()
    {
        var path = Path.Combine(
            TestFolder,
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);
        return new TestDirectory(path);
    }

    public static TestDirectory CreateWithStructure(Dictionary<string, string?> entries)
    {
        var dir = CreateEmpty();

        foreach (var (relativePath, content) in entries)
        {
            var normalized = relativePath.Replace('/', Path.DirectorySeparatorChar)
                                         .Replace('\\', Path.DirectorySeparatorChar);
            var fullPath = Path.Combine(dir.RootPath, normalized);

            if (content is null)
            {
                Directory.CreateDirectory(fullPath);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                File.WriteAllText(fullPath, content);
            }
        }

        return dir;
    }

    public void Dispose()
    {
        if (Directory.Exists(RootPath))
        {
            try
            {
                Directory.Delete(RootPath, recursive: true);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[TestDirectory] Failed to delete '{RootPath}': {ex.Message}");
            }
        }
    }
}
