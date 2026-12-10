using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

internal sealed record GetPublishedCourseQuery(
    Guid CourseId,
    Guid? ViewerId,
    bool ViewerIsAdmin) : IQuery<CourseDetailResponse>;
