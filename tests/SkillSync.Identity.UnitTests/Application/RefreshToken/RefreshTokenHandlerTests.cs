using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.RefreshToken;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.UnitTests.Application.RefreshToken;

public class RefreshTokenHandlerTests
{
    private readonly IRefreshTokenService _refreshTokenService =
        Substitute.For<IRefreshTokenService>();

    private readonly IIdentityUserService _identityUserService =
        Substitute.For<IIdentityUserService>();

    private readonly ITokenService _tokenService =
        Substitute.For<ITokenService>();

    private RefreshTokenHandler CreateHandler() =>
        new(_refreshTokenService, _identityUserService, _tokenService);

    [Fact]
    public async Task Handle_WhenRotationFails_ReturnsFailure()
    {
        _refreshTokenService
            .RotateAsync("old-token", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<RotatedRefreshToken>(IdentityErrors.InvalidRefreshToken)));

        var result = await CreateHandler().Handle(
            new RefreshTokenCommand("old-token"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidRefreshToken, result.Error);
    }

    [Fact]
    public async Task Handle_WhenRoleLookupFails_ReturnsOriginalError()
    {
        var userId = Guid.NewGuid();

        _refreshTokenService
            .RotateAsync("old-token", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Success(new RotatedRefreshToken(userId, "new-token"))));

        _identityUserService
            .GetUserRoleAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<IReadOnlyCollection<string>>(IdentityErrors.RoleRetrievalFailed)));

        var result = await CreateHandler().Handle(
            new RefreshTokenCommand("old-token"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.RoleRetrievalFailed, result.Error);
    }

    [Fact]
    public async Task Handle_WithValidToken_ReturnsNewTokens()
    {
        var userId = Guid.NewGuid();

        _refreshTokenService
            .RotateAsync("old-token", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Success(new RotatedRefreshToken(userId, "new-token"))));

        _identityUserService
            .GetUserRoleAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Success<IReadOnlyCollection<string>>(["Student"])));

        _tokenService
            .CreateAccessToken(userId, Arg.Any<IEnumerable<string>>())
            .Returns("access-token");

        var result = await CreateHandler().Handle(
            new RefreshTokenCommand("old-token"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("access-token", result.Value.AccessToken);
        Assert.Equal("new-token", result.Value.RefreshToken);
    }
}
