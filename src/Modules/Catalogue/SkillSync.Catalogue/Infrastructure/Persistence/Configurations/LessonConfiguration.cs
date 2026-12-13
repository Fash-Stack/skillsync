using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.Infrastructure.Persistence.Configurations;

internal sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("Lessons");

        builder.HasKey(lesson => lesson.Id);

        builder.Property(lesson => lesson.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(lesson => lesson.Type)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(lesson => lesson.ContentLink)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(lesson => lesson.DurationMinutes)
            .IsRequired();

        builder.Property(lesson => lesson.FreePreview)
            .IsRequired();

        builder.Property(lesson => lesson.Position)
            .IsRequired();

        builder.Property(lesson => lesson.VideoUploadId)
            .HasMaxLength(128);

        builder.Property(lesson => lesson.VideoAssetId)
            .HasMaxLength(128);

        builder.Property(lesson => lesson.VideoPlaybackId)
            .HasMaxLength(128);

        builder.Property(lesson => lesson.VideoStatus)
            .IsRequired();

        builder.Property(lesson => lesson.VideoLengthSeconds);

        builder.Property(lesson => lesson.VideoSizeBytes);

        builder.Property(lesson => lesson.VideoStatusChangedAtUtc);

        builder.HasIndex("SectionId", nameof(Lesson.Position));
    }
}
