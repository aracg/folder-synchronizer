using FluentAssertions;
using FolderSynchronizer.App;

namespace FolderSynchronizer.IntegrationTests
{
    internal static class DirectoryAssert
    {
        public static void AssertDirectoriesMatch(string sourcePath, string replicaPath)
        {
            Directory.Exists(sourcePath).Should().BeTrue($"test data validation error: source path {sourcePath} should exist");
            Directory.Exists(replicaPath).Should().BeTrue($"test data validation error: replica path {replicaPath} should exist");

            var sourceFiles = GetRelativeFiles(sourcePath);
            var replicaFiles = GetRelativeFiles(replicaPath);

            replicaFiles.Should().BeEquivalentTo(sourceFiles,
                "replica should contain exactly the same files as source");

            foreach (var relativePath in sourceFiles)
            {
                var sourceFilePath = Path.Combine(sourcePath, relativePath);
                var replicaFilePath = Path.Combine(replicaPath, relativePath);

                (new FileInfo(replicaFilePath).Length).Should().Be(new FileInfo(sourceFilePath).Length, "file sizes should match");

                var sourceContent = File.ReadAllBytes(sourceFilePath);
                var replicaContent = File.ReadAllBytes(replicaFilePath);

                replicaContent.Should().Equal(sourceContent,
                    $"file '{relativePath}' content should match between source and replica");
            }
            var sourceDirs = GetRelativeDirectories(sourcePath);
            var replicaDirs = GetRelativeDirectories(replicaPath);

            replicaDirs.Should().BeEquivalentTo(sourceDirs,
                "replica should contain exactly the same directories as source");
        }

        private static List<string> GetRelativeFiles(string rootPath)
        {
            if (!Directory.Exists(rootPath))
                return new List<string>();

            return Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(rootPath, f))
                .OrderBy(f => f, PathComparison.Comparer)
                .ToList();
        }

        private static List<string> GetRelativeDirectories(string rootPath)
        {
            if (!Directory.Exists(rootPath))
                return new List<string>();

            return Directory.GetDirectories(rootPath, "*", SearchOption.AllDirectories)
                .Select(d => Path.GetRelativePath(rootPath, d))
                .OrderBy(d => d, PathComparison.Comparer)
                .ToList();
        }
    }
}