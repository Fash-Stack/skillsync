using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using Microsoft.Extensions.Options;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Video;

internal sealed class RequestVideoUploadHandler(
    ICourseRepository courseRepository,
    IVideoService videoService,
    IOptions<VideoOptions> options)
    : ICommandHandler<RequestVideoUploadCommand, RequestVideoUploadResponse>
{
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

        var ticket = await videoService.CreateUploadAsync(command.LessonId, cancellationToken);

        if (ticket.IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(ticket.Error);

        var attach = course.AttachVideoAsset(command.LessonId, ticket.Value.UploadId);

        if (attach.IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(attach.Error);

        var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

        if (saveResult.IsFailure)
            return Result.Failure<RequestVideoUploadResponse>(saveResult.Error);

        return Result.Success(new RequestVideoUploadResponse(
            ticket.Value.UploadId,
            ticket.Value.UploadUrl.ToString()));
    }
}
