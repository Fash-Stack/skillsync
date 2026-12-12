using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Infrastructure.Persistence.Configurations;

internal sealed class InstalmentConfiguration : IEntityTypeConfiguration<Instalment>
{
    public void Configure(EntityTypeBuilder<Instalment> builder)
    {
        builder.ToTable("Instalments");

        builder.Property<Guid>("Id");
        builder.HasKey("Id");

        builder.Property(instalment => instalment.Number)
            .IsRequired();

        builder.Property(instalment => instalment.DueDate)
            .IsRequired();

        builder.OwnsOne(instalment => instalment.Amount, money =>
        {
            money.Property(value => value.Amount)
                .HasColumnName("Amount")
                .HasPrecision(18, 2)
                .IsRequired();

            money.Property(value => value.Currency)
                .HasColumnName("Currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.Property(instalment => instalment.Status)
            .IsRequired();

        builder.Property(instalment => instalment.PaidOn);

        builder.Property(instalment => instalment.ProviderReference)
            .HasMaxLength(200);

        builder.Property(instalment => instalment.Version)
            .IsRowVersion();

        builder.HasIndex("PlanId", nameof(Instalment.Number))
            .IsUnique();

        builder.HasIndex(instalment => instalment.ProviderReference)
            .IsUnique()
            .HasFilter("\"ProviderReference\" IS NOT NULL");
    }
}
