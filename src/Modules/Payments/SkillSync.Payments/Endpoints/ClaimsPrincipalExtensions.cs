using System.Security.Claims;

namespace SkillSync.Payments.Endpoints;

internal static class ClaimsPrincipalExtensions
{
    internal static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        var subject = principal.FindFirstValue("sub");

        return Guid.TryParse(subject, out var userId) ? userId : null;
    }
}
