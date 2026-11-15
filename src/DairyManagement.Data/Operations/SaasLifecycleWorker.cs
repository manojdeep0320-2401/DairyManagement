using DairyManagement.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DairyManagement.Data.Operations;

/// <summary>Runs UTC subscription and trial lifecycle transitions in an explicit platform scope.</summary>
public sealed class SaasLifecycleWorker(IServiceScopeFactory scopeFactory, ILogger<SaasLifecycleWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var billing = scope.ServiceProvider.GetRequiredService<IPlatformSaasService>();
                await billing.ProcessLifecycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "SaaS subscription lifecycle processing failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
