using Microsoft.EntityFrameworkCore;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.GetMyInstalments;

namespace SkillSync.Payments.Infrastructure.Persistence;

internal sealed class InstalmentReadQueries(PaymentsDbContext dbContext)
    : IInstalmentReadQueries
{
    public async Task<IReadOnlyList<InstalmentPlanSummary>> GetForStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken)
    {
        var plans = await dbContext.InstalmentPlans
            .AsNoTracking()
            .Include(plan => plan.Instalments)
            .Where(plan => plan.StudentId == studentId)
            .OrderByDescending(plan => plan.CreatedAtUtc)
            .ThenBy(plan => plan.Id)
            .ToListAsync(cancellationToken);

        return plans
            .Select(plan => new InstalmentPlanSummary(
                plan.Id,
                plan.CourseId,
                plan.TotalPrice.Amount,
                plan.TotalPrice.Currency,
                plan.Status.ToString(),
                plan.Instalments
                    .OrderBy(instalment => instalment.Number)
                    .Select(instalment => new InstalmentSummary(
                        instalment.Number,
                        instalment.Amount.Amount,
                        instalment.Amount.Currency,
                        instalment.DueDate,
                        instalment.Status.ToString(),
                        instalment.PaidOn))
                    .ToList()))
            .ToList();
    }
}
