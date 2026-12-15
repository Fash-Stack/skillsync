using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.GetMyInstalments;

namespace SkillSync.Payments.UnitTests.Application.Fakes;

internal sealed class FakeInstalmentReadQueries : IInstalmentReadQueries
{
    public List<InstalmentPlanSummary> Plans { get; } = [];

    public Guid? RequestedStudentId { get; private set; }

    public Task<IReadOnlyList<InstalmentPlanSummary>> GetForStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken)
    {
        RequestedStudentId = studentId;

        return Task.FromResult<IReadOnlyList<InstalmentPlanSummary>>(Plans);
    }
}
