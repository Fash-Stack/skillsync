using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Video;

internal sealed class RequestVideoUploadHandler(
    ICourseRepository courseRepository,
    IVideoService videoService,
    IOptions<VideoOptions> options,
    ILogger<RequestVideoUploadHandler> logger)
    : ICommandHandler<RequestVideoUploadCommand, RequestVideoUploadResponse>
{
    private static readonly Action<ILogger, Guid, string, Exception?> CancelFailed =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Warning,
            new EventId(1, "MuxUploadCancelFailed"),
            "Could not cancel the previous Mux upload {UploadId} for lesson {LessonId}. The new upload was saved and still works.");

    public async Task<Result<RequestVideoUploadResponse>> Handle(
        RequestVideoUploadCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.NotCourseOwner);

        if (course.EnsureDraft().IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.CourseNotEditable);

        var lesson = course.FindLesson(command.LessonId);

        if (lesson is null)
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.LessonNotFound);

        if (lesson.Type != LessonTypes.Video)
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.LessonNotVideo);

        if (command.FileType is null ||
            !options.Value.AllowedFileTypes.Contains(command.FileType, StringComparer.OrdinalIgnoreCase))
        {
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.InvalidVideoFileType);
        }

        if (command.FileSizeBytes <= 0 || command.FileSizeBytes > options.Value.MaxUploadSizeBytes)
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.VideoFileTooLarge);

        // Only an upload that is still in progress needs cancelling; a Failed
        // upload is already finished on the Mux side.
        var previousUploadId = lesson.VideoStatus == VideoStatus.Uploading
            ? lesson.VideoUploadId
            : null;

        var ticket = await videoService.CreateUploadAsync(command.LessonId, cancellationToken);

        if (ticket.IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(ticket.Error);

        var attach = course.AttachVideoAsset(command.LessonId, ticket.Value.UploadId);

        if (attach.IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(attach.Error);

        var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

        if (saveResult.IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(saveResult.Error);

        // Best effort: the new upload id is already saved, so a cancel
        // failure (for example 403 when the old upload is no longer waiting)
        // must not fail the request.
        if (!string.IsNullOrWhiteSpace(previousUploadId) &&
            !string.Equals(previousUploadId, ticket.Value.UploadId, StringComparison.Ordinal))
        {
            var cancel = await videoService.CancelUploadAsync(previousUploadId, cancellationToken);

            if (cancel.IsFailure)
                CancelFailed(logger, command.LessonId, previousUploadId, null);
        }

        return Result.Success(new RequestVideoUploadResponse(
            ticket.Value.UploadId,
            ticket.Value.UploadUrl.ToString()));
    }
}
