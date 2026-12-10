using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Register;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Identity.UnitTests.Application.Register;

public class RegisterHandlerTests
{
    private readonly IIdentityUserService _identityUserService =
        Substitute.For<IIdentityUserService>();

    [Fact]
    public async Task Handle_WithValidCommand_CreatesStudentAndReturnsUserId()
    {
        var userId = Guid.NewGuid();

        _identityUserService
            .CreateUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Roles.Student,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(userId)));

        var handler = new RegisterHandler(_identityUserService);

        var result = await handler.Handle(
            new RegisterCommand("student@example.com", "Password1!", "Sam Student"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(userId, result.Value.UserId);

        await _identityUserService.Received(1).CreateUserAsync(
            "student@example.com",
            "Password1!",
            "Sam Student",
            Roles.Student,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenUserCreationFails_ReturnsFailure()
    {
        _identityUserService
            .CreateUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<Guid>(IdentityErrors.DuplicateEmail)));

        var handler = new RegisterHandler(_identityUserService);

        var result = await handler.Handle(
            new RegisterCommand("student@example.com", "Password1!", "Sam Student"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.DuplicateEmail, result.Error);
    }
}
