using SkillSync.Payments.Application.Common;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.PayInstalment;

internal sealed class PayInstalmentValidator : ICommandValidator<PayInstalmentCommand>
{
    public Result Validate(PayInstalmentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.PlanId == Guid.Empty)
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidPlanId);
        }

        if (command.InstalmentNumber < 1)
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidInstalmentNumber);
        }

        if (!EmailAddress.IsValid(command.Email))
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidEmail);
        }

        return Result.Success();
    }
}
