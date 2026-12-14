using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Persistence;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

// Safety net for lost webhooks. Processing lessons are checked by asset id.
// Uploading lessons (no asset id yet, e.g. asset_created webhook was lost)
// are checked by upload id, which can reveal the asset id.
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
                    (lesson.VideoStatus == VideoStatus.Processing ||
                     lesson.VideoStatus == VideoStatus.Uploading) &&
                    (lesson.VideoStatusChangedAtUtc == null || lesson.VideoStatusChangedAtUtc <= cutoff) &&
                    ((lesson.VideoAssetId != null && lesson.VideoAssetId != string.Empty) ||
                     (lesson.VideoUploadId != null && lesson.VideoUploadId != string.Empty)))))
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
                if (lesson.VideoStatus is not (VideoStatus.Processing or VideoStatus.Uploading))
                    continue;

                string? assetId;

                Result<VideoAssetState> statusResult;

                if (!string.IsNullOrWhiteSpace(lesson.VideoAssetId))
                {
                    assetId = lesson.VideoAssetId;
                    statusResult = await videoService.GetAssetStatusAsync(assetId, cancellationToken);
                }
                else if (!string.IsNullOrWhiteSpace(lesson.VideoUploadId))
                {
                    statusResult = await videoService.GetUploadStatusAsync(lesson.VideoUploadId, cancellationToken);
                    assetId = statusResult.IsSuccess ? statusResult.Value.AssetId : null;
                }
                else
                {
                    continue;
                }

                if (statusResult.IsFailure)
                    continue;

                var status = statusResult.Value;

                if (status.Kind == VideoAssetStateKind.Failed)
                {
                    if (course.MarkVideoFailed(lesson.Id).IsSuccess)
                        changed = true;

                    continue;
                }

                if (string.IsNullOrWhiteSpace(assetId))
                    continue;

                var lessonChanged = false;

                if (lesson.VideoStatus == VideoStatus.Uploading &&
                    lesson.VideoAssetId != assetId)
                {
                    if (course.ApplyVideoAssetCreated(lesson.Id, assetId, status.PlaybackId).IsFailure)
                        continue;

                    lessonChanged = true;
                }

                if (status.Kind == VideoAssetStateKind.Ready &&
                    course.MarkVideoReady(
                        lesson.Id,
                        assetId,
                        status.PlaybackId ?? lesson.VideoPlaybackId,
                        status.LengthSeconds,
                        status.SizeBytes).IsSuccess)
                {
                    lessonChanged = true;
                }

                changed |= lessonChanged;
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
