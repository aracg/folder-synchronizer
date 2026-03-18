using FolderSynchronizer.App.Configuration;
using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging;

namespace FolderSynchronizer.App;

public class SyncScheduler
{
    private readonly ISyncEngine _syncEngine;
    private readonly SyncOptions _options;
    private readonly ILogger<SyncScheduler> _logger;

    public SyncScheduler(ISyncEngine syncEngine, SyncOptions options, ILogger<SyncScheduler> logger)
    {
        _syncEngine = syncEngine;
        _options = options;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        _logger.LogInformation("Scheduler started. Sync interval: {IntervalSeconds}s", _options.SyncIntervalSeconds);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                _logger.LogInformation("Starting sync cycle");

                var result = _syncEngine.Sync(_options.SourcePath, _options.ReplicaPath, ct);

                _logger.LogInformation(
                    "Sync cycle complete: {FilesCopied} copied, {DirsCreated} dirs created, " +
                    "{FilesDeleted} deleted, {DirsDeleted} dirs deleted, {Errors} error(s)",
                    result.FilesCopied, result.DirsCreated, result.FilesDeleted,
                    result.DirsDeleted, result.Errors);

                _logger.LogInformation("Next sync in {IntervalSeconds}s", _options.SyncIntervalSeconds);
                await Task.Delay(TimeSpan.FromSeconds(_options.SyncIntervalSeconds), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _logger.LogInformation("Synchronization cancelled");
        }

        _logger.LogInformation("Scheduler stopped");
    }
}
