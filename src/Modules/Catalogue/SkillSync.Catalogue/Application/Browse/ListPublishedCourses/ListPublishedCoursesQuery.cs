using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

internal sealed record ListPublishedCoursesQuery(
    int Page,
    int PageSize) : IQuery<PagedResult<CourseListItemResponse>>;
