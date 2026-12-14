using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.Infrastructure.Persistence.Configurations;

internal sealed class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.ToTable("Sections");

        builder.HasKey(section => section.Id);

        builder.Property(section => section.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(section => section.Position)
            .IsRequired();

        builder.Navigation(section => section.Lessons)
            .HasField("_lessons")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(section => section.Lessons)
            .WithOne()
            .HasForeignKey("SectionId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex("CourseId", nameof(Section.Position));
    }
}
