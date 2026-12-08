using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Browse.ListMyCourses;

internal sealed record ListMyCoursesQuery(
    int Page,
    int PageSize,
    Guid OwnerId) : IQuery<PagedResult<CourseListItemResponse>>;
