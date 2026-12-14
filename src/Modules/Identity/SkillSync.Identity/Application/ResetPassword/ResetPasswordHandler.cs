using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ResetPassword;

internal sealed class ResetPasswordHandler(
    IIdentityUserService userService,
    IRefreshTokenService refreshTokenService,
    IEmailTokenEncoder tokenEncoder) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> Handle(
        ResetPasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (!tokenEncoder.TryDecode(command.Token, out var token))
            return Result.Failure(IdentityErrors.InvalidPasswordResetLink);

        var stateResult = await userService
            .FindEmailStateByEmailAsync(command.Email, cancellationToken);

        if (stateResult.IsFailure)
            return Result.Failure(IdentityErrors.InvalidPasswordResetLink);

        var resetResult = await userService.ResetPasswordAsync(
            stateResult.Value.UserId,
            token,
            command.NewPassword,
            cancellationToken);

        if (resetResult.IsFailure)
            return resetResult;

        await refreshTokenService.RevokeAllForUserAsync(
            stateResult.Value.UserId,
            cancellationToken);

        return Result.Success();
    }
}
