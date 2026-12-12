namespace SkillSync.Payments.Application.GetMyInstalments;

internal sealed record MyInstalmentsResponse(
    IReadOnlyList<InstalmentPlanSummary> Plans);
