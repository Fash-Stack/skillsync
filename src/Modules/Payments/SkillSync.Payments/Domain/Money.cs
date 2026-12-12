using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Domain;

internal sealed record Money
{
    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public string Currency { get; }

    public static Money Create(decimal amount, string currency)
    {
        if (amount < 0)
        {
            throw new ArgumentException(
                "The amount must not be negative.",
                nameof(amount));
        }

        if (!IsValidCurrency(currency))
        {
            throw new ArgumentException(
                "The currency must be a three-letter code.",
                nameof(currency));
        }

        return new Money(
            Math.Round(amount, 2, MidpointRounding.AwayFromZero),
            currency.ToUpperInvariant());
    }

    public static bool IsValidCurrency(string? currency) =>
        !string.IsNullOrWhiteSpace(currency) &&
        currency.Length == 3 &&
        currency.All(char.IsLetter);

    public bool IsSameCurrencyAs(Money other) =>
        string.Equals(Currency, other.Currency, StringComparison.Ordinal);

    public Result<Money> Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (!IsSameCurrencyAs(other))
        {
            return Result.Failure<Money>(PaymentsErrors.CurrencyMismatch);
        }

        return Result.Success(Create(Amount + other.Amount, Currency));
    }
}
