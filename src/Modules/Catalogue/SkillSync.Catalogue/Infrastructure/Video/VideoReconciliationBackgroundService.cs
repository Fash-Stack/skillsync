using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using SkillSync.Catalogue.Application.Abstractions;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class VideoReconciliationBackgroundService(
    IServiceScopeFactory scopeFactory) : BackgroundService
{
    private static readonly TimeSpan ProcessingInterval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processors = scope.ServiceProvider.GetServices<IVideoReconciliationProcessor>();

                foreach (var processor in processors)
                    await processor.ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { /* keep polling; per-tick failure is logged by the host */ }

            try { await Task.Delay(ProcessingInterval, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
