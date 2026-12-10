using System.Security.Claims;

using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.Endpoints;

internal static class ClaimsPrincipalExtensions
{
    internal static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        var subject = principal.FindFirstValue("sub");

        return Guid.TryParse(subject, out var userId) ? userId : null;
    }
}
