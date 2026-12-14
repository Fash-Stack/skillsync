using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Application.ResetPassword;

internal sealed record ResetPasswordCommand(
    string Email,
    string Token,
    string NewPassword) : ICommand;
