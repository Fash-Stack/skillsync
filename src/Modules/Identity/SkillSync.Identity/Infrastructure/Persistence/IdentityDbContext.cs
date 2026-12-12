using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using SkillSync.Identity.Domain;
using SkillSync.Identity.Infrastructure.Identity;
using SkillSync.Identity.Infrastructure.Outbox;
using SkillSync.Identity.Infrastructure.Persistence.Configurations;

namespace SkillSync.Identity.Infrastructure.Persistence;

internal sealed class IdentityDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>,
        IDataProtectionKeyContext
{
    public IdentityDbContext(
        DbContextOptions<IdentityDbContext> options)
        : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("identity");

        modelBuilder.ApplyConfiguration(
            new ApplicationUserConfiguration());
        modelBuilder.ApplyConfiguration(
            new RefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}