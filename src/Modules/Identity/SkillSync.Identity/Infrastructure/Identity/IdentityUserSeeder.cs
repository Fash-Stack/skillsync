using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using SkillSync.SharedKernel.Security;

namespace SkillSync.Identity.Infrastructure.Identity;

internal sealed class IdentityUserSeeder(
    UserManager<ApplicationUser> userManager,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    private const string DefaultPassword = "Password1!";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment())
            return;

        await SeedUserAsync(
            configuration["Seed:Admin:Email"] ?? "admin@skillsync.local",
            configuration["Seed:Admin:Password"] ?? DefaultPassword,
            "SkillSync Admin",
            Roles.Admin,
            cancellationToken);

        await SeedUserAsync(
            configuration["Seed:Instructor:Email"] ?? "instructor@skillsync.local",
            configuration["Seed:Instructor:Password"] ?? DefaultPassword,
            "SkillSync Instructor",
            Roles.Instructor,
            cancellationToken);
    }

    private async Task SeedUserAsync(
        string email,
        string password,
        string displayName,
        string role,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = displayName,
                EmailConfirmed = true,
                LockoutEnabled = true
            };

            var createResult = await userManager.CreateAsync(user, password);

            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to seed the '{role}' user: {Describe(createResult)}");
            }
        }
        else if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;

            var updateResult = await userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to confirm the '{role}' user: {Describe(updateResult)}");
            }
        }

        if (await userManager.IsInRoleAsync(user, role))
            return;

        var roleResult = await userManager.AddToRoleAsync(user, role);

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to assign the '{role}' role: {Describe(roleResult)}");
        }
    }

    private static string Describe(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(error => error.Description));
}
