using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal interface ICourseReadRepository
{
    Task<PagedResult<CourseListItemResponse>> ListPublishedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
