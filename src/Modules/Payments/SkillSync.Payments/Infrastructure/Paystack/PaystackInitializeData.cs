using System.Text.Json.Serialization;

namespace SkillSync.Payments.Infrastructure.Paystack;

internal sealed record PaystackInitializeData(
    [property: JsonPropertyName("authorization_url")] string? AuthorizationUrl,
    [property: JsonPropertyName("access_code")] string? AccessCode,
    [property: JsonPropertyName("reference")] string? Reference);
