using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class ResendEmailSender(
    HttpClient httpClient,
    IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var resend = options.Value.Resend;

        if (string.IsNullOrWhiteSpace(resend.ApiKey))
            throw new InvalidOperationException("Email:Resend:ApiKey is missing.");

        if (string.IsNullOrWhiteSpace(resend.From))
            throw new InvalidOperationException("Email:Resend:From is missing.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(new ResendEmailRequest(
                resend.From,
                [message.To],
                message.Subject,
                message.Body))
        };

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", resend.ApiKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            throw new InvalidOperationException(
                $"Resend email request failed with status {(int)response.StatusCode}: {body}.");
        }
    }

    private sealed record ResendEmailRequest(
        [property: JsonPropertyName("from")] string From,
        [property: JsonPropertyName("to")] string[] To,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("html")] string Html);
}
