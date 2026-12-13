using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Persistence;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class VideoReconciliationProcessor(
    CatalogueDbContext dbContext,
    IVideoService videoService,
    IOptions<VideoOptions> options,
    ICourseRepository courseRepository)
    : IVideoReconciliationProcessor
{
    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-options.Value.ProcessingTimeoutMinutes);

        var courses = await dbContext.Courses
            .Include(course => course.Sections)
                .ThenInclude(section => section.Lessons)
            .Where(course => course.Sections.Any(section =>
                section.Lessons.Any(lesson =>
                    lesson.VideoStatus == VideoStatus.Processing &&
                    (lesson.VideoStatusChangedAtUtc == null || lesson.VideoStatusChangedAtUtc <= cutoff))))
            .ToListAsync(cancellationToken);

        await ProcessCoursesAsync(courses, cancellationToken);
    }

    internal async Task ProcessCoursesAsync(
        IEnumerable<Course> courses,
        CancellationToken cancellationToken)
    {
        foreach (var course in courses)
        {
            var changed = false;

            foreach (var lesson in course.Sections.SelectMany(section => section.Lessons))
            {
                if (lesson.VideoStatus != VideoStatus.Processing ||
                    string.IsNullOrWhiteSpace(lesson.VideoAssetId))
                {
                    continue;
                }

                var status = await videoService.GetAssetStatusAsync(lesson.VideoAssetId, cancellationToken);

                if (status.IsFailure)
                    continue;

                if (status.Value.Kind == VideoAssetStateKind.Ready)
                {
                    var result = course.MarkVideoReady(
                        lesson.Id,
                        lesson.VideoAssetId,
                        status.Value.PlaybackId ?? lesson.VideoPlaybackId,
                        status.Value.LengthSeconds,
                        status.Value.SizeBytes);

                    if (result.IsFailure)
                        continue;

                    changed = true;
                }
                else if (status.Value.Kind == VideoAssetStateKind.Failed)
                {
                    var result = course.MarkVideoFailed(lesson.Id);

                    if (result.IsFailure)
                        continue;

                    changed = true;
                }
            }

            if (changed)
            {
                var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

                if (saveResult.IsFailure)
                    throw new InvalidOperationException(saveResult.Error.Description);
            }
        }
    }
}
