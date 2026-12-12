using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.RecordPayment;

internal sealed class RecordPaymentValidator : ICommandValidator<RecordPaymentCommand>
{
    public Result Validate(RecordPaymentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.PlanId == Guid.Empty)
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidPlanId);
        }

        if (command.Amount <= 0)
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidAmount);
        }

        if (string.IsNullOrWhiteSpace(command.Currency) ||
            command.Currency.Length != 3 ||
            !command.Currency.All(char.IsLetter))
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidCurrency);
        }

        if (string.IsNullOrWhiteSpace(command.ProviderReference))
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidReference);
        }

        return Result.Success();
    }
}
