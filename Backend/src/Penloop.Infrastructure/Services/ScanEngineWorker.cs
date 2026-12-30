using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Penloop.Infrastructure.Services;

/// <summary>Runs in the background: every few seconds it queues the due repeating scans and works through the queue.</summary>
public sealed class ScanEngineWorker(IServiceScopeFactory scopes, ILogger<ScanEngineWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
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
