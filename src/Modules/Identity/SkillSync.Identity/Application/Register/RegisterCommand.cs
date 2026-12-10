using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Application.Register;

internal sealed record RegisterCommand(
    string Email,
    string Password,
    string DisplayName) : ICommand<RegisterResponse>;
