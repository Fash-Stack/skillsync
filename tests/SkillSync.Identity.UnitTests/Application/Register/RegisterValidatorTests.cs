using SkillSync.Identity.Application.Register;
using SkillSync.Identity.Domain;

namespace SkillSync.Identity.UnitTests.Application.Register;

public class RegisterValidatorTests
{
    private readonly RegisterValidator _validator = new();

    [Fact]
    public void Validate_WithValidCommand_Succeeds()
    {
        var result = _validator.Validate(new RegisterCommand(
            "student@example.com",
            "Password1!",
            "  Sam Student  "));

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<b>Sam</b>")]
    [InlineData("Sam <Student>")]
    public void Validate_WithInvalidDisplayName_ReturnsInvalidDisplayName(string displayName)
    {
        var result = _validator.Validate(new RegisterCommand(
            "student@example.com",
            "Password1!",
            displayName));

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidDisplayName, result.Error);
    }

    [Fact]
    public void Validate_WithTooLongDisplayName_ReturnsInvalidDisplayName()
    {
        var result = _validator.Validate(new RegisterCommand(
            "student@example.com",
            "Password1!",
            new string('a', 101)));

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidDisplayName, result.Error);
    }
}
