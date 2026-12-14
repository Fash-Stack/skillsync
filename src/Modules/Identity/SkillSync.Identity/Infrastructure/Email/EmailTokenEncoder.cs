using System.Text;

using Microsoft.AspNetCore.WebUtilities;

using SkillSync.Identity.Application.Abstractions;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class EmailTokenEncoder : IEmailTokenEncoder
{
    public string Encode(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
    }

    public bool TryDecode(string encodedToken, out string token)
    {
        token = string.Empty;

        if (string.IsNullOrWhiteSpace(encodedToken))
            return false;

        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));

            return !string.IsNullOrWhiteSpace(token);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
