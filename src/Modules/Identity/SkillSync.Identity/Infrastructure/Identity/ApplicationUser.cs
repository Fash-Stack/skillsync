using Microsoft.AspNetCore.Identity;

namespace SkillSync.Identity.Infrastructure.Identity;

internal sealed class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
}
