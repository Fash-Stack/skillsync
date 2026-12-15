using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Contracts.Events;
using SkillSync.Payments.Domain;
using SkillSync.Payments.Domain.Events;
using SkillSync.Payments.Infrastructure.Outbox;

namespace SkillSync.Payments.Infrastructure.Persistence;

internal sealed class InstalmentPlanRepository(PaymentsDbContext dbContext)
    : IInstalmentPlanRepository
{
    public void Add(InstalmentPlan plan) => dbContext.InstalmentPlans.Add(plan);

    public Task<InstalmentPlan?> GetAsync(
        Guid planId,
        CancellationToken cancellationToken) =>
        dbContext.InstalmentPlans
            .Include(plan => plan.Instalments)
            .FirstOrDefaultAsync(plan => plan.Id == planId, cancellationToken);

    public Task<InstalmentPlan?> GetUnfinishedPlanAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken) =>
        dbContext.InstalmentPlans
            .Include(plan => plan.Instalments)
            .FirstOrDefaultAsync(
                plan => plan.StudentId == studentId &&
                        plan.CourseId == courseId &&
                        (plan.Status == InstalmentPlanStatus.Active ||
                         plan.Status == InstalmentPlanStatus.Overdue),
                cancellationToken);

    public async Task<SaveChangesResult> SaveChangesAsync(
        InstalmentPlan plan,
        CancellationToken cancellationToken)
    {
        EnqueueIntegrationEvents(plan);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return new SaveChangesResult(SaveOutcome.Saved);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new SaveChangesResult(SaveOutcome.Conflict);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return new SaveChangesResult(SaveOutcome.Conflict);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is NpgsqlException { IsTransient: true })
        {
            return new SaveChangesResult(SaveOutcome.TemporaryError);
        }
        catch (NpgsqlException exception) when (exception.IsTransient)
        {
            return new SaveChangesResult(SaveOutcome.TemporaryError);
        }
        catch (Exception)
        {
            return new SaveChangesResult(SaveOutcome.Failed);
        }
    }

    public async Task<IReadOnlyList<Guid>> GetOverdueCandidateIdsAsync(
        DateOnly today,
        Guid? afterId,
        int batchSize,
        CancellationToken cancellationToken)
    {
        return await dbContext.InstalmentPlans
            .AsNoTracking()
            .Where(plan =>
                plan.Status != InstalmentPlanStatus.Completed &&
                (plan.Instalments.Any(instalment =>
                    instalment.Status == InstalmentStatus.Pending &&
                    instalment.DueDate < today) ||
                 (plan.Status != InstalmentPlanStatus.Overdue &&
                  plan.Instalments.Any(instalment =>
                      instalment.Status == InstalmentStatus.Overdue))) &&
                (afterId == null || plan.Id > afterId.Value))
            .OrderBy(plan => plan.Id)
            .Take(batchSize)
            .Select(plan => plan.Id)
            .ToListAsync(cancellationToken);
    }

    private void EnqueueIntegrationEvents(InstalmentPlan plan)
    {
        foreach (var domainEvent in plan.DomainEvents)
        {
            var integrationEvent = domainEvent switch
            {
                PaymentSucceededDomainEvent succeeded =>
                    new PaymentSucceededIntegrationEvent(
                        succeeded.PlanId,
                        succeeded.StudentId,
                        succeeded.CourseId,
                        succeeded.InstalmentNumber,
                        succeeded.Amount,
                        succeeded.Currency,
                        succeeded.ProviderReference,
                        ToUtc(succeeded.OccuredOnUtc)),

                _ => throw new InvalidOperationException(
                    $"Unsupported domain event type: {domainEvent.GetType().Name}")
            };

            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                integrationEvent.GetType().FullName!,
                JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
                ToUtc(domainEvent.OccuredOnUtc)));
        }

        plan.ClearDomainEvents();
    }

    private static DateTimeOffset ToUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
