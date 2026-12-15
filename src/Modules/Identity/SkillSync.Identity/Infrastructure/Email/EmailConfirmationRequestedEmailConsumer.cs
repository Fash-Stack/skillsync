using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Contracts.Events;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class EmailConfirmationRequestedEmailConsumer(
    IIdentityUserService userService,
    IEmailTokenEncoder tokenEncoder,
    IEmailLinkBuilder linkBuilder,
    IEmailSender emailSender)
    : IIntegrationEventConsumer<EmailConfirmationRequestedIntegrationEvent>
{
    public async Task Handle(
        EmailConfirmationRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var stateResult = await userService
            .GetEmailStateAsync(integrationEvent.UserId, cancellationToken);

        if (stateResult.IsFailure || stateResult.Value.EmailConfirmed)
            return;

        await EmailConfirmationSender.SendAsync(
            stateResult.Value,
            userService,
            tokenEncoder,
            linkBuilder,
            emailSender,
            cancellationToken);
    }
}
