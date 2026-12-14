using System.ComponentModel.DataAnnotations;

using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ResetPassword;

internal sealed class ResetPasswordValidator
    : ICommandValidator<ResetPasswordCommand>
{
    public Result Validate(ResetPasswordCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Email) ||
            !new EmailAddressAttribute().IsValid(command.Email))
        {
            return Result.Failure(IdentityErrors.InvalidEmail);
        }

        if (string.IsNullOrWhiteSpace(command.Token))
        {
            return Result.Failure(IdentityErrors.InvalidPasswordResetLink);
        }

        if (!PasswordPolicy.IsValid(command.NewPassword))
        {
            return Result.Failure(IdentityErrors.WeakPassword);
        }

        return Result.Success();
    }
}
