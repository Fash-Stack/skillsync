using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.Login;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.UnitTests.Application.Login;

public class LoginHandlerTests
{
    private readonly IIdentityUserService _identityUserService =
        Substitute.For<IIdentityUserService>();

    private readonly ITokenService _tokenService =
        Substitute.For<ITokenService>();

    private readonly IRefreshTokenService _refreshTokenService =
        Substitute.For<IRefreshTokenService>();

    private LoginHandler CreateHandler() =>
        new(_identityUserService, _tokenService, _refreshTokenService);

    [Fact]
    public async Task Handle_WhenUserDoesNotExist_ReturnsInvalidCredentials()
    {
        _identityUserService
            .FindUserByEmailAsync("missing@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<Guid>(IdentityErrors.UserNotFound)));

        var result = await CreateHandler().Handle(
            new LoginCommand("missing@example.com", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task Handle_WhenUserLookupFails_ReturnsOriginalError()
    {
        _identityUserService
            .FindUserByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<Guid>(IdentityErrors.UserCreationFailed)));

        var result = await CreateHandler().Handle(
            new LoginCommand("student@example.com", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.UserCreationFailed, result.Error);
    }

    [Fact]
    public async Task Handle_WhenPasswordIsWrong_ReturnsInvalidCredentials()
    {
        var userId = Guid.NewGuid();

        _identityUserService
            .FindUserByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(userId)));

        _identityUserService
            .CheckPasswordAsync(userId, "wrong", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(false)));

        var result = await CreateHandler().Handle(
            new LoginCommand("student@example.com", "wrong"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task Handle_WhenPasswordCheckFails_ReturnsOriginalError()
    {
        var userId = Guid.NewGuid();

        _identityUserService
            .FindUserByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(userId)));

        _identityUserService
            .CheckPasswordAsync(userId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<bool>(IdentityErrors.AccountLocked)));

        var result = await CreateHandler().Handle(
            new LoginCommand("student@example.com", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.AccountLocked, result.Error);
    }

    [Fact]
    public async Task Handle_WhenEmailIsNotConfirmed_ReturnsEmailNotConfirmed()
    {
        var userId = Guid.NewGuid();

        _identityUserService
            .FindUserByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(userId)));

        _identityUserService
            .CheckPasswordAsync(userId, "Password1!", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(true)));

        _identityUserService
            .GetEmailStateAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", false))));

        var result = await CreateHandler().Handle(
            new LoginCommand("student@example.com", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.EmailNotConfirmed, result.Error);
    }

    [Fact]
    public async Task Handle_WithValidCredentials_ReturnsTokens()
    {
        var userId = Guid.NewGuid();

        _identityUserService
            .FindUserByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(userId)));

        _identityUserService
            .CheckPasswordAsync(userId, "Password1!", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(true)));

        _identityUserService
            .GetEmailStateAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", true))));

        _identityUserService
            .GetUserRoleAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Success<IReadOnlyCollection<string>>(["Student"])));

        _tokenService
            .CreateAccessToken(userId, Arg.Any<IEnumerable<string>>())
            .Returns("access-token");

        _refreshTokenService
            .CreateAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("refresh-token"));

        var result = await CreateHandler().Handle(
            new LoginCommand("student@example.com", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("access-token", result.Value.AccessToken);
        Assert.Equal("refresh-token", result.Value.RefreshToken);
    }
}
