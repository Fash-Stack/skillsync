using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Infrastructure.Persistence.Configurations;

internal sealed class InstalmentPlanConfiguration : IEntityTypeConfiguration<InstalmentPlan>
{
    public void Configure(EntityTypeBuilder<InstalmentPlan> builder)
    {
        builder.ToTable("InstalmentPlans");

        builder.HasKey(plan => plan.Id);

        builder.Property(plan => plan.StudentId)
            .IsRequired();

        builder.Property(plan => plan.CourseId)
            .IsRequired();

        builder.Property(plan => plan.Status)
            .IsRequired();

        builder.Property(plan => plan.CreatedAtUtc)
            .IsRequired();

        builder.OwnsOne(plan => plan.TotalPrice, money =>
        {
            money.Property(value => value.Amount)
                .HasColumnName("TotalPriceAmount")
                .HasPrecision(18, 2)
                .IsRequired();

            money.Property(value => value.Currency)
                .HasColumnName("TotalPriceCurrency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.Navigation(plan => plan.Instalments)
            .HasField("_instalments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(plan => plan.Instalments)
            .WithOne()
            .HasForeignKey("PlanId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(plan => plan.StudentId);

        builder.HasIndex(plan => new { plan.StudentId, plan.CourseId })
            .IsUnique()
            .HasFilter("\"Status\" IN (0, 2)");
    }
}
