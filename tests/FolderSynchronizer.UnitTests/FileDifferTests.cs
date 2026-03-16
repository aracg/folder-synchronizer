using FluentAssertions;
using FolderSynchronizer.App;
using FolderSynchronizer.App.Sync;
using Testably.Abstractions.Testing;

namespace FolderSynchronizer.UnitTests;

[TestFixture]
public class FileDifferTests
{
    private MockFileSystem _fs = null!;
    private FileDiffer _differ = null!;

    private static readonly string Root = Path.GetPathRoot(Path.GetTempPath()) ?? "/";
    private static readonly string Source = Path.Combine(Root, "source");
    private static readonly string Replica = Path.Combine(Root, "replica");

    [SetUp]
    public void SetUp()
    {
        _fs = new MockFileSystem();
        _differ = new FileDiffer(_fs, PathComparison.Comparer);
        _fs.Directory.CreateDirectory(Source);
        _fs.Directory.CreateDirectory(Replica);
    }

    [Test]
    public void NewFileInSource_ProducesCopyOperation()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "file.txt"), "content");

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                Type = OperationType.CopyFile,
                RelativePath = "file.txt",
                IsDirectory = false,
            });
    }

    [Test]
    public void NewDirectoryInSource_ProducesCreateAndCopyOperations()
    {
        _fs.Directory.CreateDirectory(Path.Combine(Source, "subdir"));
        _fs.File.WriteAllText(Path.Combine(Source, "subdir", "file.txt"), "content");

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().HaveCount(2);
        ops.Should().Contain(o => o.Type == OperationType.CreateDirectory && o.RelativePath == "subdir");
        ops.Should().Contain(o =>
            o.Type == OperationType.CopyFile
            && o.RelativePath == Path.Combine("subdir", "file.txt"));
    }

    [Test]
    public void FileOnlyInReplica_ProducesDeleteOperation()
    {
        _fs.File.WriteAllText(Path.Combine(Replica, "stale.txt"), "old");

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                Type = OperationType.DeleteFile,
                RelativePath = "stale.txt",
                IsDirectory = false,
            });
    }

    [Test]
    public void DirectoryOnlyInReplica_ProducesDeleteOperation()
    {
        _fs.Directory.CreateDirectory(Path.Combine(Replica, "old-dir"));

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                Type = OperationType.DeleteDirectory,
                RelativePath = "old-dir",
                IsDirectory = true,
            });
    }

    [Test]
    public void FileInBoth_DifferentSize_ProducesCopyOperation()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "data.txt"), "longer content");
        _fs.File.WriteAllText(Path.Combine(Replica, "data.txt"), "short");

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Type.Should().Be(OperationType.CopyFile);
    }

    [Test]
    public void FileInBoth_SameSize_DifferentTimestamp_ProducesNoOperation()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "file.txt"), "aaa");
        _fs.File.WriteAllText(Path.Combine(Replica, "file.txt"), "aaa");

        var baseTime = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        _fs.File.SetLastWriteTimeUtc(Path.Combine(Source, "file.txt"), baseTime);
        _fs.File.SetLastWriteTimeUtc(Path.Combine(Replica, "file.txt"), baseTime.AddHours(-1));

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().BeEmpty();
    }

    [Test]
    public void FileInBoth_SameSize_DifferentContent_ProducesCopyOperation()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "file.txt"), "abc");
        _fs.File.WriteAllText(Path.Combine(Replica, "file.txt"), "xyz");

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Type.Should().Be(OperationType.CopyFile);
    }

    [Test]
    public void FileInBoth_IdenticalContent_ProducesNoOperations()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "file.txt"), "same");
        _fs.File.WriteAllText(Path.Combine(Replica, "file.txt"), "same");

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().BeEmpty();
    }

    [Test]
    public void FileInBoth_IdenticalContent_WildlyDifferentTimestamps_ProducesNoOperations()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "file.txt"), "same content");
        _fs.File.WriteAllText(Path.Combine(Replica, "file.txt"), "same content");

        _fs.File.SetLastWriteTimeUtc(Path.Combine(Source, "file.txt"),
            new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        _fs.File.SetLastWriteTimeUtc(Path.Combine(Replica, "file.txt"),
            new DateTime(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc));

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().BeEmpty();
    }

    [Test]
    public void FileInBoth_BothZeroLength_ProducesNoOperations()
    {
        _fs.File.WriteAllBytes(Path.Combine(Source, "empty.bin"), []);
        _fs.File.WriteAllBytes(Path.Combine(Replica, "empty.bin"), []);

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().BeEmpty();
    }

    [Test]
    public void FileInBoth_LargeIdenticalContent_ProducesNoOperations()
    {
        var content = new byte[200_000];
        new Random(42).NextBytes(content);

        _fs.File.WriteAllBytes(Path.Combine(Source, "big.bin"), content);
        _fs.File.WriteAllBytes(Path.Combine(Replica, "big.bin"), content);

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().BeEmpty();
    }

    [Test]
    public void FileInBoth_LargeContentDiffersNearStart_Detected()
    {
        var content = new byte[200_000];
        var modified = (byte[])content.Clone();
        modified[10] = 0xFF;

        _fs.File.WriteAllBytes(Path.Combine(Source, "big.bin"), content);
        _fs.File.WriteAllBytes(Path.Combine(Replica, "big.bin"), modified);

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Type.Should().Be(OperationType.CopyFile);
    }

    [Test]
    public void FileInBoth_LargeContentDiffersNearEnd_Detected()
    {
        var content = new byte[200_000];
        var modified = (byte[])content.Clone();
        modified[199_999] = 0xFF;

        _fs.File.WriteAllBytes(Path.Combine(Source, "big.bin"), content);
        _fs.File.WriteAllBytes(Path.Combine(Replica, "big.bin"), modified);

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Type.Should().Be(OperationType.CopyFile);
    }

    [Test]
    public void EmptyDirectoryInSource_AbsentFromReplica_ProducesCreateOperation()
    {
        _fs.Directory.CreateDirectory(Path.Combine(Source, "empty"));

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                Type = OperationType.CreateDirectory,
                RelativePath = "empty",
            });
    }

    [Test]
    public void DirectoryCreation_ParentsBeforeChildren()
    {
        _fs.Directory.CreateDirectory(Path.Combine(Source, "a", "b", "c"));

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().HaveCount(3);
        ops.Should().OnlyContain(o => o.Type == OperationType.CreateDirectory);
        ops.Select(o => o.RelativePath).Should().ContainInOrder(
            "a",
            Path.Combine("a", "b"),
            Path.Combine("a", "b", "c"));
    }

    [Test]
    public void DirectoryDeletion_ChildrenBeforeParents()
    {
        _fs.Directory.CreateDirectory(Path.Combine(Replica, "x", "y", "z"));

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().HaveCount(3);
        ops.Should().OnlyContain(o => o.Type == OperationType.DeleteDirectory);
        ops.Select(o => o.RelativePath).Should().ContainInOrder(
            Path.Combine("x", "y", "z"),
            Path.Combine("x", "y"),
            "x");
    }

    [Test]
    public void CaseInsensitiveFileSystem_SameFileDifferentCase_NoOperation()
    {
        var fs = new MockFileSystem(o => o.SimulatingOperatingSystem(SimulationMode.Windows));
        var differ = new FileDiffer(fs, StringComparer.OrdinalIgnoreCase);

        const string source = @"C:\source";
        const string replica = @"C:\replica";
        fs.Directory.CreateDirectory(source);
        fs.Directory.CreateDirectory(replica);

        fs.File.WriteAllText(@"C:\source\File.TXT", "content");
        fs.File.WriteAllText(@"C:\replica\file.txt", "content");

        var ops = differ.ComputeDiff(source, replica);

        ops.Should().BeEmpty();
    }

    [Test]
    public void CaseSensitiveFileSystem_SameFileDifferentCase_ProducesCopyAndDelete()
    {
        var fs = new MockFileSystem(o => o.SimulatingOperatingSystem(SimulationMode.Linux));
        var differ = new FileDiffer(fs, StringComparer.Ordinal);

        const string source = "/source";
        const string replica = "/replica";
        fs.Directory.CreateDirectory(source);
        fs.Directory.CreateDirectory(replica);

        fs.File.WriteAllText("/source/File.TXT", "content");
        fs.File.WriteAllText("/replica/file.txt", "content");

        var ops = differ.ComputeDiff(source, replica);

        ops.Should().HaveCount(2);
        ops.Should().Contain(o => o.Type == OperationType.CopyFile && o.RelativePath == "File.TXT");
        ops.Should().Contain(o => o.Type == OperationType.DeleteFile && o.RelativePath == "file.txt");
    }

    [Test]
    public void SymlinkedFile_ExcludedFromDiff()
    {
        _fs.File.WriteAllText(Path.Combine(Source, "real.txt"), "content");

        var targetFile = Path.Combine(Root, "link-target.txt");
        _fs.File.WriteAllText(targetFile, "linked content");
        _fs.File.CreateSymbolicLink(Path.Combine(Source, "link.txt"), targetFile);

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().ContainSingle();
        ops[0].RelativePath.Should().Be("real.txt");
    }

    [Test]
    public void SymlinkedDirectory_NotTraversed()
    {
        _fs.Directory.CreateDirectory(Path.Combine(Source, "real-dir"));
        _fs.File.WriteAllText(Path.Combine(Source, "real-dir", "file.txt"), "content");

        var targetDir = Path.Combine(Root, "link-target-dir");
        _fs.Directory.CreateDirectory(targetDir);
        _fs.File.WriteAllText(Path.Combine(targetDir, "secret.txt"), "secret");
        _fs.Directory.CreateSymbolicLink(Path.Combine(Source, "linked-dir"), targetDir);

        var ops = _differ.ComputeDiff(Source, Replica);

        ops.Should().NotContain(o => o.RelativePath.Contains("linked-dir"));
        ops.Should().NotContain(o => o.RelativePath.Contains("secret"));
    }
}
