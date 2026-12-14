using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;

namespace SkillSync.Payments.UnitTests.Application.Fakes;

internal sealed class FakeInstalmentPlanRepository : IInstalmentPlanRepository
{
    private readonly Dictionary<Guid, InstalmentPlan> _plans = [];

    public SaveChangesResult SaveResult { get; set; } = new(SaveOutcome.Saved);

    public int SaveCount { get; private set; }

    public bool AddCalled { get; private set; }

    public void Add(InstalmentPlan plan)
    {
        AddCalled = true;
        _plans[plan.Id] = plan;
    }

    public Task<InstalmentPlan?> GetAsync(
        Guid planId,
        CancellationToken cancellationToken) =>
        Task.FromResult(_plans.GetValueOrDefault(planId));

    public Task<InstalmentPlan?> GetUnfinishedPlanAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken) =>
        Task.FromResult(_plans.Values.FirstOrDefault(plan =>
            plan.StudentId == studentId &&
            plan.CourseId == courseId &&
            plan.Status != InstalmentPlanStatus.Completed));

    public Task<SaveChangesResult> SaveChangesAsync(
        InstalmentPlan plan,
        CancellationToken cancellationToken)
    {
        SaveCount++;
        _plans[plan.Id] = plan;

        return Task.FromResult(SaveResult);
    }

    public Task<IReadOnlyList<Guid>> GetOverdueCandidateIdsAsync(
        DateOnly today,
        Guid? afterId,
        int batchSize,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids = _plans.Values
            .Where(plan =>
                plan.Status != InstalmentPlanStatus.Completed &&
                (plan.Instalments.Any(instalment =>
                    instalment.Status == InstalmentStatus.Pending &&
                    instalment.DueDate < today) ||
                 (plan.Status != InstalmentPlanStatus.Overdue &&
                  plan.Instalments.Any(instalment =>
                      instalment.Status == InstalmentStatus.Overdue))) &&
                (afterId == null || plan.Id.CompareTo(afterId.Value) > 0))
            .OrderBy(plan => plan.Id)
            .Take(batchSize)
            .Select(plan => plan.Id)
            .ToList();

        return Task.FromResult(ids);
    }

    public void Seed(InstalmentPlan plan) => _plans[plan.Id] = plan;
}
