using System.Diagnostics;
using FluentAssertions;
using FolderSynchronizer.App;
using FolderSynchronizer.App.Configuration;
using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging.Abstractions;

namespace FolderSynchronizer.UnitTests;

[TestFixture]
public class SyncSchedulerTests
{
    private static SyncOptions CreateOptions(int intervalSeconds = 0) =>
        new()
        {
            SourcePath = "/source",
            ReplicaPath = "/replica",
            LogFilePath = "/log.txt",
            SyncIntervalSeconds = intervalSeconds,
        };

    [Test]
    public async Task RunAsync_InvokesSyncRepeatedly_UntilCancelled()
    {
        using var cts = new CancellationTokenSource();
        var engine = new StubSyncEngine(cts, cancelAfterCalls: 3);
        var scheduler = new SyncScheduler(engine, CreateOptions(), NullLogger<SyncScheduler>.Instance);

        await scheduler.RunAsync(cts.Token);

        engine.CallCount.Should().Be(3);
    }

    [Test]
    public async Task RunAsync_MeasuresIntervalFromEndOfSync_FinishToStartSemantics()
    {
        using var cts = new CancellationTokenSource();
        var engine = new StubSyncEngine(cts, cancelAfterCalls: 2)
        {
            SyncDuration = TimeSpan.FromMilliseconds(300),
        };
        var scheduler = new SyncScheduler(engine, CreateOptions(intervalSeconds: 1), NullLogger<SyncScheduler>.Instance);

        var sw = Stopwatch.StartNew();
        await scheduler.RunAsync(cts.Token);
        sw.Stop();

        // Finish-to-start: 300ms sync1 + 1000ms delay + 300ms sync2 ≈ 1600ms
        // start-to-start would be ≈ 1300ms
        sw.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(1500));
    }

    [Test]
    public async Task RunAsync_CancellationDuringSync_ExitsGracefully()
    {
        using var cts = new CancellationTokenSource();
        var engine = new StubSyncEngine(cts, cancelAfterCalls: 1);
        var scheduler = new SyncScheduler(engine, CreateOptions(intervalSeconds: 60), NullLogger<SyncScheduler>.Instance);

        Func<Task> act = () => scheduler.RunAsync(cts.Token);
        await act.Should().NotThrowAsync();

        engine.CallCount.Should().Be(1);
    }

    [Test]
    public async Task RunAsync_CancellationDuringDelay_ExitsGracefully()
    {
        using var cts = new CancellationTokenSource();
        var engine = new StubSyncEngine();
        var scheduler = new SyncScheduler(engine, CreateOptions(intervalSeconds: 10), NullLogger<SyncScheduler>.Instance);

        var task = scheduler.RunAsync(cts.Token);
        await Task.Delay(200);
        cts.Cancel();

        Func<Task> act = () => task;
        await act.Should().NotThrowAsync();

        engine.CallCount.Should().BeGreaterThanOrEqualTo(1);
    }

    private class StubSyncEngine : ISyncEngine
    {
        private readonly CancellationTokenSource? _cts;
        private readonly int _cancelAfterCalls;

        public int CallCount { get; private set; }
        public TimeSpan SyncDuration { get; init; }

        public StubSyncEngine(CancellationTokenSource? cts = null, int cancelAfterCalls = int.MaxValue)
        {
            _cts = cts;
            _cancelAfterCalls = cancelAfterCalls;
        }

        public SyncResult Sync(string sourcePath, string replicaPath, CancellationToken ct = default)
        {
            if (SyncDuration > TimeSpan.Zero)
            {
                Thread.Sleep(SyncDuration);
            }                

            CallCount++;

            if (CallCount >= _cancelAfterCalls)
            {
                _cts?.Cancel();
            }

            ct.ThrowIfCancellationRequested();

            return new SyncResult();
        }
    }
}
