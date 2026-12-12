using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.ConfirmEmail;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.UnitTests.Application.ConfirmEmail;

public class ConfirmEmailHandlerTests
{
    private readonly IIdentityUserService _userService =
        Substitute.For<IIdentityUserService>();

    [Fact]
    public async Task Handle_WhenTokenCannotBeDecoded_ReturnsInvalidLink()
    {
        var handler = new ConfirmEmailHandler(
            _userService,
            new StubEmailTokenEncoder(false, string.Empty));

        var result = await handler.Handle(
            new ConfirmEmailCommand(Guid.NewGuid(), "encoded"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrors.InvalidEmailConfirmationLink, result.Error);

        await _userService.DidNotReceive().ConfirmEmailAsync(
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithDecodedToken_ConfirmsEmail()
    {
        var userId = Guid.NewGuid();

        _userService
            .ConfirmEmailAsync(userId, "raw-token", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var handler = new ConfirmEmailHandler(
            _userService,
            new StubEmailTokenEncoder(true, "raw-token"));

        var result = await handler.Handle(
            new ConfirmEmailCommand(userId, "encoded"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _userService.Received(1).ConfirmEmailAsync(
            userId,
            "raw-token",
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
