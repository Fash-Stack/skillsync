using System.Text.Json.Serialization;

namespace SkillSync.Payments.Infrastructure.Paystack;

internal sealed record PaystackInitializeResponse(
    [property: JsonPropertyName("status")] bool Status,
    [property: JsonPropertyName("message")] string? Message,
    [property: JsonPropertyName("data")] PaystackInitializeData? Data);
