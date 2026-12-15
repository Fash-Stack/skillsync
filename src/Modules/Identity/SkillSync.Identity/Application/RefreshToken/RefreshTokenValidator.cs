using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.RefreshToken;

internal sealed class RefreshTokenValidator : ICommandValidator<RefreshTokenCommand>
{
    public Result Validate(RefreshTokenCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Result.Failure(IdentityErrors.InvalidRefreshToken);
        }

        return Result.Success();
    }
}
