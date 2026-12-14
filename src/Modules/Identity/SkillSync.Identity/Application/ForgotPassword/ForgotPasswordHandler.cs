using SkillSync.Identity.Application.Abstractions;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ForgotPassword;

internal sealed class ForgotPasswordHandler(
    IIdentityUserService userService) : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> Handle(
        ForgotPasswordCommand command,
        CancellationToken cancellationToken)
    {
        var stateResult = await userService
            .FindEmailStateByEmailAsync(command.Email, cancellationToken);

        if (stateResult.IsFailure)
            return Result.Success();

        return await userService.QueuePasswordResetAsync(
            stateResult.Value.UserId,
            cancellationToken);
    }
}
