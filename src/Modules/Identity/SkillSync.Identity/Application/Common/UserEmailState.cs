namespace SkillSync.Identity.Application.Common;

internal sealed record UserEmailState(Guid UserId, string Email, bool EmailConfirmed);
