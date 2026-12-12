using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Application.StartInstalmentPlan;

internal sealed record StartInstalmentPlanResponse(
    Guid PlanId,
    string PaymentLinkUrl,
    string Reference,
    bool ReusedExistingPlan,
    int Parts,
    Money FirstInstalmentAmount);
