namespace SkillSync.Payments.Application.StartInstalmentPlan;

internal sealed record StartInstalmentPlanResponse(
    Guid PlanId,
    string PaymentLinkUrl,
    string Reference);
