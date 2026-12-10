using System.ComponentModel.DataAnnotations;

using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ResendConfirmation;

internal sealed class ResendConfirmationValidator
    : ICommandValidator<ResendConfirmationCommand>
{
    public Result Validate(ResendConfirmationCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Email) ||
            !new EmailAddressAttribute().IsValid(command.Email))
        {
            return Result.Failure(IdentityErrors.InvalidEmail);
        }

        return Result.Success();
    }
}
