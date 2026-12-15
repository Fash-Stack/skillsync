using SkillSync.Identity.Application.Common;

namespace SkillSync.Identity.Application.Abstractions;

internal interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
