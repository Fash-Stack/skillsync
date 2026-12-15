using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.Common;

namespace SkillSync.Payments.Infrastructure.Overdue;

// Finds unfinished plans with late unpaid instalments (plus wrong-state
// plans whose status does not match their instalments) and marks them
// overdue. Runs in keyset batches by id. Each plan is handled in its
// own scope: a save conflict (another copy, or a payment at the same
// moment) skips that plan and the next run retries it. Only counts
// are logged. Relies on Instalment.Version concurrency, so two app
// copies cannot double-apply: the second save conflicts and skips.
internal sealed partial class OverdueInstalmentProcessor(
    IServiceScopeFactory scopeFactory,
    ILogger<OverdueInstalmentProcessor> logger,
    TimeProvider timeProvider) : IOverdueInstalmentProcessor
{
    internal const int BatchSize = 100;

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Overdue check done. PlansChecked={PlansChecked} PlansChanged={PlansChanged} PlansSkipped={PlansSkipped}.")]
    private partial void LogSummary(int plansChecked, int plansChanged, int plansSkipped);

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        var today = WestAfricaTime.Today(timeProvider);
        var plansChecked = 0;
        var plansChanged = 0;
        var plansSkipped = 0;

        Guid? afterId = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            List<Guid> candidateIds;

            await using (var batchScope = scopeFactory.CreateAsyncScope())
            {
                var batchRepository = batchScope.ServiceProvider
                    .GetRequiredService<IInstalmentPlanRepository>();

                var ids = await batchRepository.GetOverdueCandidateIdsAsync(
                    today, afterId, BatchSize, cancellationToken);

                candidateIds = [.. ids];
            }

            if (candidateIds.Count == 0)
                break;

            foreach (var planId in candidateIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                plansChecked++;
                afterId = planId;

                try
                {
                    await using var planScope = scopeFactory.CreateAsyncScope();
                    var repository = planScope.ServiceProvider
                        .GetRequiredService<IInstalmentPlanRepository>();

                    var plan = await repository.GetAsync(planId, cancellationToken);

                    if (plan is null)
                    {
                        plansSkipped++;
                        continue;
                    }

                    var changed = plan.MarkOverdueIfLate(today);
                    changed |= plan.RecomputeStatus();

                    if (!changed)
                        continue;

                    var result = await repository.SaveChangesAsync(plan, cancellationToken);

                    if (result.IsSuccess)
                        plansChanged++;
                    else
                        plansSkipped++;
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    plansSkipped++;
                }
            }

            if (candidateIds.Count < BatchSize)
                break;
        }

        LogSummary(plansChecked, plansChanged, plansSkipped);
    }
}
