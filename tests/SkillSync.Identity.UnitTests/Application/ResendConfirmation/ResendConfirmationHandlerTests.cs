using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.ResendConfirmation;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.UnitTests.Application.ResendConfirmation;

public class ResendConfirmationHandlerTests
{
    private readonly IIdentityUserService _userService =
        Substitute.For<IIdentityUserService>();

    private ResendConfirmationHandler CreateHandler() => new(_userService);

    [Fact]
    public async Task Handle_WhenUserDoesNotExist_ReturnsSuccessWithoutQueueing()
    {
        _userService
            .FindEmailStateByEmailAsync("missing@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                Result.Failure<UserEmailState>(IdentityErrors.UserNotFound)));

        var result = await CreateHandler().Handle(
            new ResendConfirmationCommand("missing@example.com"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _userService.DidNotReceive().QueueEmailConfirmationAsync(
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenEmailIsAlreadyConfirmed_ReturnsSuccessWithoutQueueing()
    {
        var userId = Guid.NewGuid();

        _userService
            .FindEmailStateByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", true))));

        var result = await CreateHandler().Handle(
            new ResendConfirmationCommand("student@example.com"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _userService.DidNotReceive().QueueEmailConfirmationAsync(
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenEmailIsUnconfirmed_QueuesConfirmation()
    {
        var userId = Guid.NewGuid();

        _userService
            .FindEmailStateByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(
                new UserEmailState(userId, "student@example.com", false))));

        _userService
            .QueueEmailConfirmationAsync(userId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var result = await CreateHandler().Handle(
            new ResendConfirmationCommand("student@example.com"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _userService.Received(1).QueueEmailConfirmationAsync(
            userId,
            Arg.Any<CancellationToken>());
    }
}
