using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Outbox;
using SkillSync.Catalogue.Infrastructure.Persistence.Configurations;

namespace SkillSync.Catalogue.Infrastructure.Persistence;

internal sealed class CatalogueDbContext(
    DbContextOptions<CatalogueDbContext> options)
    : DbContext(options)
{
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("catalogue");

        modelBuilder.ApplyConfiguration(new CourseConfiguration());
        modelBuilder.ApplyConfiguration(new SectionConfiguration());
        modelBuilder.ApplyConfiguration(new LessonConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
