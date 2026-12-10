namespace SkillSync.Identity.Application.Me;

internal sealed record CurrentUserResponse(
    Guid Id,
    string DisplayName,
    IReadOnlyCollection<string> Roles);
