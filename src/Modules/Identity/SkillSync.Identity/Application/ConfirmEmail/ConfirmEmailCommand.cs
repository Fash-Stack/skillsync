using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Application.ConfirmEmail;

internal sealed record ConfirmEmailCommand(
    Guid UserId,
    string Token) : ICommand;
