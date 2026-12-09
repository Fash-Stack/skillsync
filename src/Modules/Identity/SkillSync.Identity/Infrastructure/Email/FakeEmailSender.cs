using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class FakeEmailSender(FakeEmailStore store) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        store.Add(message);

        return Task.CompletedTask;
    }
}
