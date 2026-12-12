using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;

namespace SkillSync.Identity.Infrastructure.Email;

internal static class EmailConfirmationSender
{
    public static async Task SendAsync(
        UserEmailState user,
        IIdentityUserService userService,
        IEmailTokenEncoder tokenEncoder,
        IEmailLinkBuilder linkBuilder,
        IEmailSender emailSender,
        CancellationToken cancellationToken)
    {
        var tokenResult = await userService
            .GenerateEmailConfirmationTokenAsync(user.UserId, cancellationToken);

        if (tokenResult.IsFailure)
            return;

        var encodedToken = tokenEncoder.Encode(tokenResult.Value);
        var link = linkBuilder.BuildEmailConfirmationLink(user.UserId, encodedToken);
        var (subject, body) = EmailTemplates.EmailConfirmation(link);

        await emailSender.SendAsync(
            new EmailMessage(user.Email, subject, body),
            cancellationToken);
    }
}
