namespace SkillSync.Payments.Application.GetMyInstalments;

internal sealed record InstalmentPlanSummary(
    Guid PlanId,
    Guid CourseId,
    decimal TotalAmount,
    string Currency,
    string Status,
    IReadOnlyList<InstalmentSummary> Instalments);
