namespace SkillSync.Payments.Application.Common;

internal sealed class PaymentsOptions
{
    public const string SectionName = "Payments";

    public string[] SupportedCurrencies { get; init; } = ["NGN"];

    public long MaxCoursePrice { get; init; } = 10_000_000;

    public bool SupportsCurrency(string? currency) =>
        !string.IsNullOrWhiteSpace(currency) &&
        SupportedCurrencies.Any(supported =>
            string.Equals(supported, currency, StringComparison.OrdinalIgnoreCase));
}
