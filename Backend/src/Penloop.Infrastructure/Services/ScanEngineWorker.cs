using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Penloop.Infrastructure.Services;

public sealed class ScanWorkerOptions
{
    /// <summary>How many scans one server runs at the same time.</summary>
    public int MaxParallelScans { get; set; } = 3;
}

/// <summary>Runs in the background: every few seconds it queues the due repeating scans and works through the queue.</summary>
public sealed class ScanEngineWorker(
    IServiceScopeFactory scopes, IOptions<ScanWorkerOptions> options, ILogger<ScanEngineWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    // Each loop runs one scan at a time and has its own DbContext, so the loops share nothing but the queue in the database.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(Enumerable.Range(0, options.Value.MaxParallelScans).Select(_ => WorkAsync(stoppingToken)));

    private async Task WorkAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var worked = false;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<ScanProcessor>();
                await processor.QueueDueScansAsync(stoppingToken);
                worked = await processor.RunNextAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // for example MySQL is restarting: log it and try again
                logger.LogError(ex, "The scan worker failed");
            }

            if (!worked)
            {
                await Task.Delay(Pause, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }
}
