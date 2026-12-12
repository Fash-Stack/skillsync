using SkillSync.Payments.Application.GetMyInstalments;

namespace SkillSync.Payments.Application.Abstractions;

internal interface IInstalmentReadQueries
{
    Task<IReadOnlyList<InstalmentPlanSummary>> GetForStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken);
}
