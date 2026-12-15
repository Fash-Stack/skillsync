using SkillSync.Payments.Application.Common;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.StartInstalmentPlan;

internal sealed class StartInstalmentPlanValidator(TimeProvider timeProvider)
    : ICommandValidator<StartInstalmentPlanCommand>
{
    public Result Validate(StartInstalmentPlanCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.CourseId == Guid.Empty)
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidCourseId);
        }

        if (!EmailAddress.IsValid(command.Email))
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidEmail);
        }

        if (command.Parts is < 2 or > 12)
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidPartsRange);
        }

        var today = WestAfricaTime.Today(timeProvider);

        if (command.FirstDueDate < today ||
            command.FirstDueDate > today.AddDays(30))
        {
            return Result.Failure(PaymentsApplicationErrors.InvalidDueDate);
        }

        return Result.Success();
    }
}
