using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Video;

internal sealed class GetFreePreviewPlayLinkHandler(
    ICourseRepository courseRepository,
    IVideoService videoService)
    : IQueryHandler<GetFreePreviewPlayLinkQuery, FreePreviewPlayLinkResponse>
{
    public async Task<Result<FreePreviewPlayLinkResponse>> Handle(
        GetFreePreviewPlayLinkQuery query,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(query.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure<FreePreviewPlayLinkResponse>(CatalogueErrors.CourseNotFound);

        if (course.Status != CourseStatus.Published)
            return Result.Failure<FreePreviewPlayLinkResponse>(CatalogueErrors.CourseNotPublished);

        var lesson = course.FindLesson(query.LessonId);

        if (lesson is null)
            return Result.Failure<FreePreviewPlayLinkResponse>(CatalogueErrors.LessonNotFound);

        if (!lesson.FreePreview)
            return Result.Failure<FreePreviewPlayLinkResponse>(CatalogueErrors.LessonNotFreePreview);

        if (lesson.VideoStatus != VideoStatus.Ready)
            return Result.Failure<FreePreviewPlayLinkResponse>(CatalogueErrors.VideoNotReady);

        if (string.IsNullOrWhiteSpace(lesson.VideoPlaybackId))
            return Result.Failure<FreePreviewPlayLinkResponse>(CatalogueErrors.VideoNotReady);

        var link = await videoService.GetPlayLinkAsync(lesson.VideoPlaybackId, cancellationToken);

        if (link.IsFailure)
            return Result.Failure<FreePreviewPlayLinkResponse>(link.Error);

        return Result.Success(new FreePreviewPlayLinkResponse(link.Value.PlayUrl.ToString()));
    }
}
