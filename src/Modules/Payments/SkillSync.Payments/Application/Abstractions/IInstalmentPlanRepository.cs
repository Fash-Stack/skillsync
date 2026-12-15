using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Application.Abstractions;

internal interface IInstalmentPlanRepository
{
    void Add(InstalmentPlan plan);

    Task<InstalmentPlan?> GetAsync(
        Guid planId,
        CancellationToken cancellationToken);

    Task<InstalmentPlan?> GetUnfinishedPlanAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken);

    Task<SaveChangesResult> SaveChangesAsync(
        InstalmentPlan plan,
        CancellationToken cancellationToken);

    // Ids of plans the overdue job should look at, in id order after
    // afterId: unfinished plans with a late Pending instalment, plus
    // self-healing candidates (an Overdue instalment but plan status
    // is not Overdue). Completed plans are never returned.
    Task<IReadOnlyList<Guid>> GetOverdueCandidateIdsAsync(
        DateOnly today,
        Guid? afterId,
        int batchSize,
        CancellationToken cancellationToken);
}
