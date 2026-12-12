using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Infrastructure.Persistence.Configurations;

internal sealed class PaymentNeedsReviewConfiguration : IEntityTypeConfiguration<PaymentNeedsReview>
{
    public void Configure(EntityTypeBuilder<PaymentNeedsReview> builder)
    {
        builder.ToTable("PaymentNeedsReview");

        builder.HasKey(review => review.Id);

        builder.Property(review => review.Reference)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(review => review.PlanId)
            .IsRequired();

        builder.Property(review => review.InstalmentNumber)
            .IsRequired();

        builder.Property(review => review.Amount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(review => review.Currency)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(review => review.Reason)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(review => review.ReceivedAtUtc)
            .IsRequired();

        builder.Property(review => review.Status)
            .IsRequired();

        builder.HasIndex(review => review.Reference)
            .IsUnique();

        builder.HasIndex(review => review.PlanId);
    }
}
