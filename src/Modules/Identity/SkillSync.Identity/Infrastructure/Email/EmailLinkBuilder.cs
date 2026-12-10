using Microsoft.Extensions.Options;

using SkillSync.Identity.Application.Abstractions;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class EmailLinkBuilder(IOptions<EmailOptions> options) : IEmailLinkBuilder
{
    public string BuildEmailConfirmationLink(Guid userId, string encodedToken)
    {
        var baseUrl = GetBaseUrl();

        return $"{baseUrl}/confirm-email?userId={userId}&token={encodedToken}";
    }

    public string BuildPasswordResetLink(string email, string encodedToken)
    {
        var baseUrl = GetBaseUrl();

        return $"{baseUrl}/reset-password?email={Uri.EscapeDataString(email)}&token={encodedToken}";
    }

    private string GetBaseUrl()
    {
        var baseUrl = options.Value.WebAppBaseUrl;

        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Email:WebAppBaseUrl is missing.");

        return baseUrl.TrimEnd('/');
    }
}
