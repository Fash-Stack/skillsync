namespace SkillSync.Payments.Infrastructure.Paystack;

internal sealed class PaystackOptions
{
    public const string SectionName = "Payments:Paystack";

    public string SecretKey { get; init; } = string.Empty;

    public string? WebhookSigningSecret { get; init; }

    public string? CallbackUrl { get; init; }
}
