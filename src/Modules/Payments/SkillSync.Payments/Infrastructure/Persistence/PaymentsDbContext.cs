using Microsoft.EntityFrameworkCore;

using SkillSync.Payments.Domain;
using SkillSync.Payments.Infrastructure.Outbox;
using SkillSync.Payments.Infrastructure.Persistence.Configurations;

namespace SkillSync.Payments.Infrastructure.Persistence;

internal sealed class PaymentsDbContext(
    DbContextOptions<PaymentsDbContext> options)
    : DbContext(options)
{
    public DbSet<InstalmentPlan> InstalmentPlans => Set<InstalmentPlan>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<PaymentNeedsReview> PaymentNeedsReviews => Set<PaymentNeedsReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("payments");

        modelBuilder.ApplyConfiguration(new InstalmentPlanConfiguration());
        modelBuilder.ApplyConfiguration(new InstalmentConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentNeedsReviewConfiguration());
    }
}
