using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ConfirmEmail;

internal sealed class ConfirmEmailValidator : ICommandValidator<ConfirmEmailCommand>
{
    public Result Validate(ConfirmEmailCommand command)
    {
        if (command.UserId == Guid.Empty ||
            string.IsNullOrWhiteSpace(command.Token))
        {
            return Result.Failure(IdentityErrors.InvalidEmailConfirmationLink);
        }

        return Result.Success();
    }
}
