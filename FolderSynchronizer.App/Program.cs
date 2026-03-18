using System.IO.Abstractions;
using FolderSynchronizer.App.Configuration;
using FolderSynchronizer.App.Sync;
using Microsoft.Extensions.Logging;
using Serilog;

namespace FolderSynchronizer.App
{
    internal class Program
    {
        static async Task<int> Main(string[] args)
        {
            if (!TryParseArgs(args, out var options))
            {
                PrintUsage();
                return 1;
            }

            var fileSystem = new FileSystem();
            var validator = new OptionsValidator(fileSystem);
            var validation = validator.Validate(options);

            if (!validation.IsValid)
            {
                Console.Error.WriteLine($"Error: {validation.ErrorMessage}");
                return 1;
            }

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.Console()
                .WriteTo.File(
                    options.LogFilePath,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 5,
                    shared: true)
                .CreateLogger();

            using var loggerFactory = LoggerFactory.Create(builder =>
                builder.AddSerilog(dispose: true));

            var differ = new FileDiffer(fileSystem, PathComparison.Comparer, options.FileCompareMode);
            var executor = new FileOperationExecutor(fileSystem, loggerFactory.CreateLogger<FileOperationExecutor>(), options.ErrorMode);
            var engine = new SyncEngine(differ, executor, loggerFactory.CreateLogger<SyncEngine>());
            var scheduler = new SyncScheduler(engine, options, loggerFactory.CreateLogger<SyncScheduler>());

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            try
            {
                await scheduler.RunAsync(cts.Token);
                return 0;
            }
            catch (Exception ex)
            {
                if (ex is IOException or UnauthorizedAccessException)
                {
                    Log.Error(ex, "File operation error, aborting the sync");
                    Console.Error.WriteLine($"File operation error: {ex.Message}");
                }
                else if (ex is OperationCanceledException)
                {
                    return 0;
                }
                else
                {
                    Log.Fatal(ex, "Unexpected application error!");
                    Console.Error.WriteLine($"Unexpected Error: {ex.Message}");
                }
                return 2;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static bool TryParseArgs(string[] args, out SyncOptions options)
        {
            options = null!;

            int positionalCount = args.Count(a => !a.StartsWith("--"));
            if (positionalCount != 4)
                return false;

            var positional = args.Where(a => !a.StartsWith("--")).ToArray();

            if (!int.TryParse(positional[3], out int interval) || interval <= 0)
            {
                Console.Error.WriteLine($"Error: interval-seconds must be a positive integer, got '{positional[3]}'");
                return false;
            }

            var errorMode = args.Contains("--quit-on-error", StringComparer.OrdinalIgnoreCase)
                ? ErrorMode.QuitOnError
                : ErrorMode.ContinueOnError;

            var compareMode = args.Contains("--compare-content", StringComparer.OrdinalIgnoreCase)
                ? FileCompareMode.Content
                : FileCompareMode.Timestamp;

            options = new SyncOptions
            {
                SourcePath = positional[0],
                ReplicaPath = positional[1],
                LogFilePath = positional[2],
                SyncIntervalSeconds = interval,
                ErrorMode = errorMode,
                FileCompareMode = compareMode,
            };
            return true;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: FolderSynchronizer.App <source> <replica> <log-file> <interval-seconds> [options]");
            Console.Error.WriteLine();
            Console.Error.WriteLine("Arguments:");
            Console.Error.WriteLine("  source             Path to the source directory");
            Console.Error.WriteLine("  replica            Path to the replica directory");
            Console.Error.WriteLine("  log-file           Path to the log file");
            Console.Error.WriteLine("  interval-seconds   Sync interval in seconds (positive integer)");
            Console.Error.WriteLine();
            Console.Error.WriteLine("Options:");
            Console.Error.WriteLine("  --quit-on-error    Stop on first file operation error (default: continue)");
            Console.Error.WriteLine("  --compare-content  Compare file contents byte-by-byte (slower) instead of using");
            Console.Error.WriteLine("                     last-write-time as a proxy (faster, but sometimes can miss changes)");
        }
    }
}
