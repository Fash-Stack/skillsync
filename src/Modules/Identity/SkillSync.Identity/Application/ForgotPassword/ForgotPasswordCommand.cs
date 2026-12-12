using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Application.ForgotPassword;

internal sealed record ForgotPasswordCommand(string Email) : ICommand;
