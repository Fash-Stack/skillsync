using System.ComponentModel.DataAnnotations;

using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ForgotPassword;

internal sealed class ForgotPasswordValidator
    : ICommandValidator<ForgotPasswordCommand>
{
    public Result Validate(ForgotPasswordCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Email) ||
            !new EmailAddressAttribute().IsValid(command.Email))
        {
            return Result.Failure(IdentityErrors.InvalidEmail);
        }

        return Result.Success();
    }
}
