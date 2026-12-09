using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.ForgotPassword;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.UnitTests.Application.ForgotPassword;

public class ForgotPasswordHandlerTests
{
    private readonly IIdentityUserService _userService =
        Substitute.For<IIdentityUserService>();

    private ForgotPasswordHandler CreateHandler() => new(_userService);

    [Fact]
    public async Task Handle_WhenUserDoesNotExist_ReturnsSuccessWithoutQueueing()
    {
        _userService
            .FindEmailStateByEmailAsync("missing@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<UserEmailState>(IdentityErrors.UserNotFound)));

        var result = await CreateHandler().Handle(
            new ForgotPasswordCommand("missing@example.com"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _userService.DidNotReceive().QueuePasswordResetAsync(
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenUserExists_QueuesPasswordReset()
    {
        var userId = Guid.NewGuid();

        _userService
            .FindEmailStateByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", true))));

        _userService
            .QueuePasswordResetAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var result = await CreateHandler().Handle(
            new ForgotPasswordCommand("student@example.com"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _userService.Received(1).QueuePasswordResetAsync(
            userId,
            Arg.Any<CancellationToken>());
    }
}
