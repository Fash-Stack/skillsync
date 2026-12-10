using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.Infrastructure.Persistence.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");

        builder.HasKey(course => course.Id);

        builder.Property(course => course.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(course => course.ShortDescription)
            .HasMaxLength(500);

        builder.Property(course => course.Level)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(course => course.Language)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(course => course.Price)
            .IsRequired();

        builder.Property(course => course.Currency)
            .IsRequired()
            .HasMaxLength(3);

        builder.Property(course => course.Status)
            .IsRequired();

        builder.Property(course => course.CreatedAtUtc)
            .IsRequired();

        builder.Property(course => course.PublishedAtUtc);

        builder.Property(course => course.ReturnedReason)
            .HasMaxLength(1000);

        builder.Property(course => course.HasEverBeenPublished)
            .IsRequired();

        builder.Property(course => course.Version)
            .IsRowVersion();

        builder.Navigation(course => course.Sections)
            .HasField("_sections")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(course => course.Status);

        builder.HasIndex(course => course.InstructorId);

        builder.HasMany(course => course.Sections)
            .WithOne()
            .HasForeignKey("CourseId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
