using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SkillSync.Payments.Application.Abstractions;

namespace SkillSync.Payments.Infrastructure.Overdue;

// Same loop shape as the other background services: run now (catch-up
// after downtime), then wait the configured interval. Whole-run
// failures are logged and the loop continues; shutdown is clean via
// the stopping token.
internal sealed partial class OverdueInstalmentBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<OverdueJobOptions> options,
    ILogger<OverdueInstalmentBackgroundService> logger) : BackgroundService
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Overdue instalment check failed; will retry next cycle.")]
    private partial void LogRunFailed(Exception exception);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        var interval = TimeSpan.FromMinutes(options.Value.IntervalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<IOverdueInstalmentProcessor>();

                await processor.ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogRunFailed(exception);
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
