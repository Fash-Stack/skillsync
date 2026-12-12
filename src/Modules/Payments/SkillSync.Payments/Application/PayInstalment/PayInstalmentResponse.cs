using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Application.PayInstalment;

internal sealed record PayInstalmentResponse(
    Guid PlanId,
    int InstalmentNumber,
    Money Amount,
    string PaymentLinkUrl,
    string Reference);
