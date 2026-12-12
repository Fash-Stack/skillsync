using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Video;

internal sealed record GetFreePreviewPlayLinkQuery(
    Guid CourseId,
    Guid LessonId) : IQuery<FreePreviewPlayLinkResponse>;
