using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Application.ResendConfirmation;

internal sealed record ResendConfirmationCommand(string Email) : ICommand;
