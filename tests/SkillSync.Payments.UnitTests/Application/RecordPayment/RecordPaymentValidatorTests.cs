using SkillSync.Payments.Application;
using SkillSync.Payments.Application.RecordPayment;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Application.RecordPayment;

public class RecordPaymentValidatorTests
{
    private static RecordPaymentCommand Command(
        Guid? planId = null,
        decimal amount = 10m,
        string currency = "NGN",
        string reference = "ref-1") =>
        new(planId ?? Guid.NewGuid(), amount, currency, reference);

    [Fact]
    public void Valid_command_passes()
    {
        var result = new RecordPaymentValidator().Validate(Command());

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Empty_plan_id_is_rejected()
    {
        var result = new RecordPaymentValidator().Validate(
            Command(planId: Guid.Empty));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidPlanId, result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_amount_is_rejected(int amount)
    {
        var result = new RecordPaymentValidator().Validate(
            Command(amount: amount));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidAmount, result.Error);
    }

    [Theory]
    [InlineData("NG")]
    [InlineData("NGN1")]
    public void Bad_currency_is_rejected(string currency)
    {
        var result = new RecordPaymentValidator().Validate(
            Command(currency: currency));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidCurrency, result.Error);
    }

    [Fact]
    public void Empty_reference_is_rejected()
    {
        var result = new RecordPaymentValidator().Validate(
            Command(reference: " "));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidReference, result.Error);
    }
}
