using System.ComponentModel.DataAnnotations;

using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.Register;

internal sealed class RegisterValidator : ICommandValidator<RegisterCommand>
{
    public Result Validate(RegisterCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Email) ||
             !new EmailAddressAttribute().IsValid(command.Email))
        {
            return Result.Failure(IdentityErrors.InvalidEmail);
        }

        if (!DisplayNamePolicy.IsValid(command.DisplayName))
        {
            return Result.Failure(IdentityErrors.InvalidDisplayName);
        }

        if (!PasswordPolicy.IsValid(command.Password))
        {
            return Result.Failure(IdentityErrors.WeakPassword);
        }

        return Result.Success();
    }
}
