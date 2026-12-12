using SkillSync.Payments.Application;
using SkillSync.Payments.Application.StartInstalmentPlan;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Application.StartInstalmentPlan;

public class StartInstalmentPlanValidatorTests
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 1, 1);

    private static StartInstalmentPlanValidator CreateValidator(DateTimeOffset? now = null) =>
        new(new FakeTimeProvider(now ?? UtcNow));

    private static StartInstalmentPlanCommand Command(
        Guid? courseId = null,
        string email = "student@example.com",
        int parts = 3,
        DateOnly? firstDueDate = null) =>
        new(
            Guid.NewGuid(),
            email,
            courseId ?? Guid.NewGuid(),
            parts,
            firstDueDate ?? Today);

    [Fact]
    public void Valid_command_passes()
    {
        var result = CreateValidator().Validate(Command());

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Empty_course_id_is_rejected()
    {
        var result = CreateValidator().Validate(Command(courseId: Guid.Empty));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidCourseId, result.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("two@@example.com")]
    [InlineData("no-domain@")]
    [InlineData("space in@example.com")]
    public void Invalid_email_is_rejected(string email)
    {
        var result = CreateValidator().Validate(Command(email: email));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidEmail, result.Error);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(13)]
    public void Parts_outside_the_range_are_rejected(int parts)
    {
        var result = CreateValidator().Validate(Command(parts: parts));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidPartsRange, result.Error);
    }

    [Fact]
    public void Due_date_before_today_is_rejected()
    {
        var result = CreateValidator().Validate(
            Command(firstDueDate: Today.AddDays(-1)));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidDueDate, result.Error);
    }

    [Fact]
    public void Due_date_more_than_thirty_days_ahead_is_rejected()
    {
        var result = CreateValidator().Validate(
            Command(firstDueDate: Today.AddDays(31)));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidDueDate, result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public void Due_date_boundaries_are_allowed(int daysAhead)
    {
        var result = CreateValidator().Validate(
            Command(firstDueDate: Today.AddDays(daysAhead)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Today_is_computed_in_west_africa_time()
    {
        var validator = CreateValidator(new DateTimeOffset(
            2025, 12, 31, 23, 30, 0, TimeSpan.Zero));

        Assert.True(validator.Validate(Command(firstDueDate: new DateOnly(2026, 1, 1))).IsSuccess);

        var result = validator.Validate(Command(firstDueDate: new DateOnly(2025, 12, 31)));

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidDueDate, result.Error);
    }
}
