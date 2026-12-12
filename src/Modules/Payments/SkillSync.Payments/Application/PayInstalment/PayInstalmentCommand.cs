using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Application.PayInstalment;

internal sealed record PayInstalmentCommand(
    Guid StudentId,
    string Email,
    Guid PlanId,
    int InstalmentNumber) : ICommand<PayInstalmentResponse>;
