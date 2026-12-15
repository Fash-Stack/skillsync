using SkillSync.Identity.Application.Abstractions;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ResendConfirmation;

internal sealed class ResendConfirmationHandler(
    IIdentityUserService userService) : ICommandHandler<ResendConfirmationCommand>
{
    public async Task<Result> Handle(
        ResendConfirmationCommand command,
        CancellationToken cancellationToken)
    {
        var stateResult = await userService
            .FindEmailStateByEmailAsync(command.Email, cancellationToken);

        if (stateResult.IsFailure || stateResult.Value.EmailConfirmed)
            return Result.Success();

        return await userService.QueueEmailConfirmationAsync(
            stateResult.Value.UserId,
            cancellationToken);
    }
}
