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

        if (!IsValidEmail(command.Email))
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

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254)
        {
            return false;
        }

        if (email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var atIndex = email.IndexOf('@');

        if (atIndex <= 0 || atIndex != email.LastIndexOf('@') ||
            atIndex == email.Length - 1)
        {
            return false;
        }

        var domain = email[(atIndex + 1)..];

        return domain.Contains('.') &&
               !domain.StartsWith('.') &&
               !domain.EndsWith('.');
    }
}
