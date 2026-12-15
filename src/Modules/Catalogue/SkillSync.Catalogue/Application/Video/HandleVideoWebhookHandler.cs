using Microsoft.Extensions.Logging;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Video;

// Idempotent: a repeated or late event never moves a lesson backwards.
// Ready/Failed are terminal here; only a new upload (StartUpload) leaves Failed.
internal sealed class HandleVideoWebhookHandler(
    ICourseRepository courseRepository,
    IVideoWebhookProcessor webhookProcessor,
    ILogger<HandleVideoWebhookHandler> logger)
    : ICommandHandler<HandleVideoWebhookCommand>
{
    private static readonly Action<ILogger, string, Exception?> UnknownLesson = LoggerMessage.Define<string>(
        LogLevel.Warning,
        new EventId(1, "MuxWebhookUnknownLesson"),
        "Mux webhook ignored: no lesson found for {Identifiers}.");

    private static readonly Action<ILogger, Guid, Exception?> StaleUpload = LoggerMessage.Define<Guid>(
        LogLevel.Warning,
        new EventId(2, "MuxWebhookStaleUpload"),
        "Mux webhook ignored: it belongs to an older upload or asset for lesson {LessonId}.");

    public async Task<Result> Handle(HandleVideoWebhookCommand command, CancellationToken cancellationToken)
    {
        var outcome = await webhookProcessor.ProcessAsync(
            command.SignatureHeader,
            command.Body,
            cancellationToken);

        if (outcome.IsFailure)
            return Result.Failure(outcome.Error);

        var @event = outcome.Value;

        if (@event.Action == VideoWebhookAction.None)
            return Result.Success();

        Course? course;

        try
        {
            course = await FindCourseAsync(@event, cancellationToken);
        }
        catch (TemporaryVideoStoreException)
        {
            return Result.Failure(CatalogueErrors.TemporaryWebhookFailure);
        }

        var lesson = course is null ? null : FindLesson(course, @event);

        if (course is null || lesson is null)
        {
            UnknownLesson(logger, Describe(@event), null);
            return Result.Success();
        }

        if (@event.Action == VideoWebhookAction.AssetCreated &&
            string.IsNullOrWhiteSpace(@event.AssetId))
        {
            return Result.Failure(CatalogueErrors.InvalidWebhookPayload);
        }

        // An event from an upload that the lesson no longer points to must not
        // attach its asset to the lesson.
        if (BelongsToOlderUploadOrAsset(@event, lesson))
        {
            StaleUpload(logger, lesson.Id, null);
            return Result.Success();
        }

        // Duplicate / late events: already applied, or would move backwards.
        if (IsDuplicateOrBackwards(@event, lesson))
            return Result.Success();

        var result = @event.Action switch
        {
            VideoWebhookAction.AssetCreated =>
                course.ApplyVideoAssetCreated(lesson.Id, @event.AssetId ?? string.Empty, @event.PlaybackId),
            VideoWebhookAction.Ready =>
                course.MarkVideoReady(lesson.Id, @event.AssetId, @event.PlaybackId, @event.LengthSeconds, @event.SizeBytes),
            VideoWebhookAction.Failed => course.MarkVideoFailed(lesson.Id),
            _ => Result.Success()
        };

        if (result.IsFailure)
            return Result.Success();

        try
        {
            return await courseRepository.SaveChangesAsync(course, cancellationToken);
        }
        catch (TemporaryVideoStoreException)
        {
            return Result.Failure(CatalogueErrors.TemporaryWebhookFailure);
        }
    }

    private async Task<Course?> FindCourseAsync(VideoWebhookEvent @event, CancellationToken cancellationToken)
    {
        if (@event.LessonId is { } lessonId)
        {
            var byLesson = await courseRepository.GetByVideoLessonAsync(lessonId, cancellationToken);

            if (byLesson is not null)
                return byLesson;
        }

        if (!string.IsNullOrWhiteSpace(@event.AssetId))
        {
            var byAsset = await courseRepository.GetByVideoAssetIdAsync(@event.AssetId, cancellationToken);

            if (byAsset is not null)
                return byAsset;
        }

        if (!string.IsNullOrWhiteSpace(@event.UploadId))
        {
            return await courseRepository.GetByVideoUploadIdAsync(@event.UploadId, cancellationToken);
        }

        return null;
    }

    private static Lesson? FindLesson(Course course, VideoWebhookEvent @event)
    {
        if (@event.LessonId is { } lessonId && course.FindLesson(lessonId) is { } byId)
            return byId;

        return course.FindLessonByVideoAsset(@event.AssetId)
               ?? course.FindLessonByVideoUpload(@event.UploadId);
    }

    private static bool BelongsToOlderUploadOrAsset(VideoWebhookEvent @event, Lesson lesson)
    {
        if (!string.IsNullOrWhiteSpace(@event.UploadId))
        {
            return !string.Equals(lesson.VideoUploadId, @event.UploadId, StringComparison.Ordinal);
        }

        // Asset events normally carry upload_id. Without it, a known asset id
        // that differs from the lesson's asset id is the only signal we have.
        return !string.IsNullOrWhiteSpace(@event.AssetId) &&
               !string.IsNullOrWhiteSpace(lesson.VideoAssetId) &&
               !string.Equals(lesson.VideoAssetId, @event.AssetId, StringComparison.Ordinal);
    }

    private static bool IsDuplicateOrBackwards(VideoWebhookEvent @event, Lesson lesson) =>
        (lesson.VideoStatus, @event.Action) switch
        {
            (VideoStatus.Ready, _) => true,
            (VideoStatus.Failed, _) => true,
            (VideoStatus.None, _) => true,
            (VideoStatus.Processing, VideoWebhookAction.AssetCreated)
                when lesson.VideoAssetId == @event.AssetId &&
                     (@event.PlaybackId is null || lesson.VideoPlaybackId == @event.PlaybackId) => true,
            _ => false
        };

    private static string Describe(VideoWebhookEvent @event) =>
        $"lesson={@event.LessonId?.ToString() ?? "-"}, upload={@event.UploadId ?? "-"}, asset={@event.AssetId ?? "-"}";
}
