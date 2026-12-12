using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Application.RecordPayment;

internal sealed record RecordPaymentCommand(
    Guid PlanId,
    int InstalmentNumber,
    decimal Amount,
    decimal ChargedAmount,
    string Currency,
    string ProviderReference) : ICommand;
