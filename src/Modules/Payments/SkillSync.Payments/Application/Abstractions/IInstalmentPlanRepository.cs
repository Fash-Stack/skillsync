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
}
