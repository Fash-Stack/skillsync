using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Infrastructure.Outbox;

namespace SkillSync.Catalogue.Infrastructure.Persistence;

internal sealed class CatalogueDbContext(
    DbContextOptions<CatalogueDbContext> options)
    : DbContext(options)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("catalogue");

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
