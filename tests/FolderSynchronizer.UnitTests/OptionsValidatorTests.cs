using FluentAssertions;
using FolderSynchronizer.App.Configuration;
using Testably.Abstractions.Testing;

namespace FolderSynchronizer.UnitTests;

[TestFixture]
public class OptionsValidatorTests
{
    private MockFileSystem _fs = null!;
    private OptionsValidator _validator = null!;

    private static readonly string Root = Path.GetPathRoot(Path.GetTempPath()) ?? "/";
    private static readonly string Source = Path.Combine(Root, "source");
    private static readonly string Replica = Path.Combine(Root, "replica");
    private static readonly string LogFile = Path.Combine(Root, "logs", "sync.log");

    [SetUp]
    public void SetUp()
    {
        _fs = new MockFileSystem();
        _validator = new OptionsValidator(_fs);
        _fs.Directory.CreateDirectory(Source);
        _fs.Directory.CreateDirectory(Replica);
    }

    private SyncOptions MakeValidOptions() => new()
    {
        SourcePath = Source,
        ReplicaPath = Replica,
        LogFilePath = LogFile,
        SyncIntervalSeconds = 30,
    };

    [Test]
    public void ValidOptions_Accepted()
    {
        var result = _validator.Validate(MakeValidOptions());
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void SourceEqualsReplica_Rejected()
    {
        var options = MakeValidOptions() with { ReplicaPath = Source };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
    }

    [Test]
    public void ReplicaIsSubdirectoryOfSource_Rejected()
    {
        var nested = Path.Combine(Source, "sub");
        _fs.Directory.CreateDirectory(nested);
        var options = MakeValidOptions() with { ReplicaPath = nested };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void SourceIsSubdirectoryOfReplica_Rejected()
    {
        var nested = Path.Combine(Replica, "sub");
        _fs.Directory.CreateDirectory(nested);
        var options = MakeValidOptions() with { SourcePath = nested };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void LogFileInsideSource_Rejected()
    {
        var options = MakeValidOptions() with { LogFilePath = Path.Combine(Source, "sync.log") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void LogFileInsideReplica_Rejected()
    {
        var options = MakeValidOptions() with { LogFilePath = Path.Combine(Replica, "sync.log") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void LogFileOutsideSourceWithSimilarPrefix_Accepted()
    {
        var trickyLogDir = Path.Combine(Root, "sourceFoo");
        var options = MakeValidOptions() with { LogFilePath = Path.Combine(trickyLogDir, "sync.log") };

        var result = _validator.Validate(options);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void NonExistentSource_Rejected()
    {
        var options = MakeValidOptions() with { SourcePath = Path.Combine(Root, "missing") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void NonExistentReplica_Rejected()
    {
        var options = MakeValidOptions() with { ReplicaPath = Path.Combine(Root, "missing") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void ZeroInterval_Rejected()
    {
        var options = MakeValidOptions() with { SyncIntervalSeconds = 0 };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void NegativeInterval_Rejected()
    {
        var options = MakeValidOptions() with { SyncIntervalSeconds = -5 };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void ReadOnlyReplica_Rejected()
    {
        _fs.Intercept.Creating(
            FileSystemTypes.File,
            _ => throw new UnauthorizedAccessException("Access denied"));

        var result = _validator.Validate(MakeValidOptions());

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("not writable");
    }
}
