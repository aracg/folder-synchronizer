using FluentAssertions;
using FolderSynchronizer.App.Configuration;

namespace FolderSynchronizer.UnitTests;

[TestFixture]
public class OptionsValidatorTests
{
    private OptionsValidator _validator = null!;
    private string _tempRoot = null!;
    private string _sourcePath = null!;
    private string _replicaPath = null!;
    private string _logFilePath = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new OptionsValidator();
        _tempRoot = Path.Combine(Path.GetTempPath(), "OptionsValidatorTests", Guid.NewGuid().ToString("N"));
        _sourcePath = Path.Combine(_tempRoot, "source");
        _replicaPath = Path.Combine(_tempRoot, "replica");
        _logFilePath = Path.Combine(_tempRoot, "sync.log");

        Directory.CreateDirectory(_sourcePath);
        Directory.CreateDirectory(_replicaPath);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private SyncOptions MakeValidOptions() => new()
    {
        SourcePath = _sourcePath,
        ReplicaPath = _replicaPath,
        LogFilePath = _logFilePath,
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
        var options = MakeValidOptions() with { ReplicaPath = _sourcePath };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
    }

    [Test]
    public void ReplicaIsSubdirectoryOfSource_Rejected()
    {
        var nested = Path.Combine(_sourcePath, "sub");
        Directory.CreateDirectory(nested);
        var options = MakeValidOptions() with { ReplicaPath = nested };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void SourceIsSubdirectoryOfReplica_Rejected()
    {
        var nested = Path.Combine(_replicaPath, "sub");
        Directory.CreateDirectory(nested);
        var options = MakeValidOptions() with { SourcePath = nested };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void LogFileInsideSource_Rejected()
    {
        var options = MakeValidOptions() with { LogFilePath = Path.Combine(_sourcePath, "sync.log") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void LogFileInsideReplica_Rejected()
    {
        var options = MakeValidOptions() with { LogFilePath = Path.Combine(_replicaPath, "sync.log") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void NonExistentSource_Rejected()
    {
        var options = MakeValidOptions() with { SourcePath = Path.Combine(_tempRoot, "missing") };
        var result = _validator.Validate(options);
        result.IsValid.Should().BeFalse();
    }

    [Test]
    public void NonExistentReplica_Rejected()
    {
        var options = MakeValidOptions() with { ReplicaPath = Path.Combine(_tempRoot, "missing") };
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
}
