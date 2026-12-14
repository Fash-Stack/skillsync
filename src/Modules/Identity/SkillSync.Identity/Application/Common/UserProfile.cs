namespace SkillSync.Identity.Application.Common;

internal sealed record UserProfile(
    Guid Id,
    string DisplayName,
    IReadOnlyCollection<string> Roles);
