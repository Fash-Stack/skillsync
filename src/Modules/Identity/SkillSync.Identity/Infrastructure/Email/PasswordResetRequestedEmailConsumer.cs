using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Contracts.Events;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class PasswordResetRequestedEmailConsumer(
    IIdentityUserService userService,
    IEmailTokenEncoder tokenEncoder,
    IEmailLinkBuilder linkBuilder,
    IEmailSender emailSender)
    : IIntegrationEventConsumer<PasswordResetRequestedIntegrationEvent>
{
    public async Task Handle(
        PasswordResetRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var stateResult = await userService
            .GetEmailStateAsync(integrationEvent.UserId, cancellationToken);

        if (stateResult.IsFailure)
            return;

        var tokenResult = await userService
            .GeneratePasswordResetTokenAsync(integrationEvent.UserId, cancellationToken);

        if (tokenResult.IsFailure)
            return;

        var encodedToken = tokenEncoder.Encode(tokenResult.Value);
        var link = linkBuilder.BuildPasswordResetLink(stateResult.Value.Email, encodedToken);
        var (subject, body) = EmailTemplates.PasswordReset(link);

        await emailSender.SendAsync(
            new EmailMessage(stateResult.Value.Email, subject, body),
            cancellationToken);
    }
}
