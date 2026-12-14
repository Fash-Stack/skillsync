using SkillSync.Payments.Application;
using SkillSync.Payments.Application.PayInstalment;

namespace SkillSync.Payments.UnitTests.Application.PayInstalment;

public class PayInstalmentValidatorTests
{
    private readonly PayInstalmentValidator _validator = new();

    [Fact]
    public void Valid_command_passes()
    {
        var command = new PayInstalmentCommand(
            Guid.NewGuid(),
            "student@example.com",
            Guid.NewGuid(),
            1);

        Assert.True(_validator.Validate(command).IsSuccess);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@localhost")]
    public void Invalid_email_fails(string email)
    {
        var command = new PayInstalmentCommand(
            Guid.NewGuid(),
            email,
            Guid.NewGuid(),
            1);

        var result = _validator.Validate(command);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidEmail, result.Error);
    }

    [Fact]
    public void Empty_plan_id_fails()
    {
        var command = new PayInstalmentCommand(
            Guid.NewGuid(),
            "student@example.com",
            Guid.Empty,
            1);

        var result = _validator.Validate(command);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidPlanId, result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_instalment_number_fails(int number)
    {
        var command = new PayInstalmentCommand(
            Guid.NewGuid(),
            "student@example.com",
            Guid.NewGuid(),
            number);

        var result = _validator.Validate(command);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidInstalmentNumber, result.Error);
    }
}
