using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.ResetPassword;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.UnitTests.Application.ResetPassword;

public class ResetPasswordHandlerTests
{
    private readonly IIdentityUserService _userService =
        Substitute.For<IIdentityUserService>();

    private readonly IRefreshTokenService _refreshTokenService =
        Substitute.For<IRefreshTokenService>();

    private ResetPasswordHandler CreateHandler(IEmailTokenEncoder tokenEncoder) =>
        new(_userService, _refreshTokenService, tokenEncoder);

    [Fact]
    public async Task Handle_WhenTokenCannotBeDecoded_ReturnsInvalidLink()
    {
        var handler = CreateHandler(new StubEmailTokenEncoder(false, string.Empty));

        var result = await handler.Handle(
            new ResetPasswordCommand("student@example.com", "encoded", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidPasswordResetLink, result.Error);

        await _userService.DidNotReceive().FindEmailStateByEmailAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenUserDoesNotExist_ReturnsInvalidLink()
    {
        _userService
            .FindEmailStateByEmailAsync("missing@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<UserEmailState>(IdentityErrors.UserNotFound)));

        var handler = CreateHandler(new StubEmailTokenEncoder(true, "raw-token"));

        var result = await handler.Handle(
            new ResetPasswordCommand("missing@example.com", "encoded", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidPasswordResetLink, result.Error);

        await _refreshTokenService.DidNotReceive().RevokeAllForUserAsync(
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenResetFails_ReturnsErrorWithoutRevokingTokens()
    {
        var userId = Guid.NewGuid();

        _userService
            .FindEmailStateByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", true))));

        _userService
            .ResetPasswordAsync(
                userId,
                "raw-token",
                "Password1!",
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure(IdentityErrors.InvalidPasswordResetLink)));

        var handler = CreateHandler(new StubEmailTokenEncoder(true, "raw-token"));

        var result = await handler.Handle(
            new ResetPasswordCommand("student@example.com", "encoded", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidPasswordResetLink, result.Error);

        await _refreshTokenService.DidNotReceive().RevokeAllForUserAsync(
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenResetSucceeds_RevokesAllRefreshTokens()
    {
        var userId = Guid.NewGuid();

        _userService
            .FindEmailStateByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", true))));

        _userService
            .ResetPasswordAsync(
                userId,
                "raw-token",
                "Password1!",
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var handler = CreateHandler(new StubEmailTokenEncoder(true, "raw-token"));

        var result = await handler.Handle(
            new ResetPasswordCommand("student@example.com", "encoded", "Password1!"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _refreshTokenService.Received(1).RevokeAllForUserAsync(
            userId,
            Arg.Any<CancellationToken>());
    }

    private sealed class StubEmailTokenEncoder(
        bool canDecode,
        string decodedToken) : IEmailTokenEncoder
    {
        public string Encode(string token) => token;

        public bool TryDecode(string encodedToken, out string token)
        {
            token = decodedToken;

            return canDecode;
        }
    }
}
