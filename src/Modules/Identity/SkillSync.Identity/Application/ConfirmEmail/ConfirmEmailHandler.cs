using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.ConfirmEmail;

internal sealed class ConfirmEmailHandler(
    IIdentityUserService userService,
    IEmailTokenEncoder tokenEncoder) : ICommandHandler<ConfirmEmailCommand>
{
    public async Task<Result> Handle(
        ConfirmEmailCommand command,
        CancellationToken cancellationToken)
    {
        if (!tokenEncoder.TryDecode(command.Token, out var token))
            return Result.Failure(IdentityErrors.InvalidEmailConfirmationLink);

        return await userService.ConfirmEmailAsync(
            command.UserId,
            token,
            cancellationToken);
    }
}
