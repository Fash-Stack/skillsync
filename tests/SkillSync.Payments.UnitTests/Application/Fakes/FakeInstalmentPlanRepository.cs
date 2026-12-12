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

    public void Seed(InstalmentPlan plan) => _plans[plan.Id] = plan;
}
