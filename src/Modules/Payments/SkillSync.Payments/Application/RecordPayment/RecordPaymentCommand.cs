using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Application.RecordPayment;

internal sealed record RecordPaymentCommand(
    Guid PlanId,
    decimal Amount,
    string Currency,
    string ProviderReference) : ICommand;
