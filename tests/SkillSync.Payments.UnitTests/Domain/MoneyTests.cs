using SkillSync.Payments.Domain;

namespace SkillSync.Payments.UnitTests.Domain;

public class MoneyTests
{
    [Fact]
    public void Adding_same_currency_succeeds()
    {
        var result = Money.Create(10.25m, "ngn").Add(Money.Create(2.50m, "NGN"));

        Assert.True(result.IsSuccess);
        Assert.Equal(12.75m, result.Value.Amount);
        Assert.Equal("NGN", result.Value.Currency);
    }

    [Fact]
    public void Adding_different_currencies_fails()
    {
        var result = Money.Create(10m, "NGN").Add(Money.Create(10m, "USD"));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.CurrencyMismatch, result.Error);
    }

    [Fact]
    public void Create_normalises_lowercase_currency()
    {
        var money = Money.Create(10m, "usd");

        Assert.Equal("USD", money.Currency);
    }

    [Fact]
    public void Create_refuses_negative_amount()
    {
        Assert.Throws<ArgumentException>(() => Money.Create(-1m, "NGN"));
    }

    [Fact]
    public void Create_refuses_bad_currency()
    {
        Assert.Throws<ArgumentException>(() => Money.Create(10m, "N"));
        Assert.Throws<ArgumentException>(() => Money.Create(10m, "NGN1"));
        Assert.Throws<ArgumentException>(() => Money.Create(10m, string.Empty));
    }
}
