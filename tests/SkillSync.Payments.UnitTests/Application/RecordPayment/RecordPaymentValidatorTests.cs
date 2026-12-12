using SkillSync.Payments.Application;
using SkillSync.Payments.Application.RecordPayment;

namespace SkillSync.Payments.UnitTests.Application.RecordPayment;

public class RecordPaymentValidatorTests
{
    private static RecordPaymentCommand Command(
        Guid? planId = null,
        int instalmentNumber = 1,
        decimal amount = 10m,
        decimal chargedAmount = 10m,
        string currency = "NGN",
        string reference = "ref-1") =>
        new(planId ?? Guid.NewGuid(), instalmentNumber, amount, chargedAmount, currency, reference);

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
    public void Non_positive_instalment_number_is_rejected(int number)
    {
        var result = new RecordPaymentValidator().Validate(
            Command(instalmentNumber: number));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidInstalmentNumber, result.Error);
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

    [Fact]
    public void Empty_reference_is_rejected()
    {
        var result = new RecordPaymentValidator().Validate(
            Command(reference: " "));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidReference, result.Error);
    }
}
