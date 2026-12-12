using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Application.Abstractions;

internal sealed record PaymentLinkRequest(
    Guid PlanId,
    Guid StudentId,
    int InstalmentNumber,
    Money Amount,
    string Email,
    string Reference);
