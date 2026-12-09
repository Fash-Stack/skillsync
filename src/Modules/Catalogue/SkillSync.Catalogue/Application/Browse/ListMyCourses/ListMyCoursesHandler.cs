using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Browse.ListMyCourses;

internal sealed class ListMyCoursesHandler(
    ICourseReadRepository courseReadRepository)
    : IQueryHandler<ListMyCoursesQuery, PagedResult<CourseListItemResponse>>
{
    private const int MaxPageSize = 100;

    public async Task<Result<PagedResult<CourseListItemResponse>>> Handle(
        ListMyCoursesQuery query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

        var result = await courseReadRepository.ListByOwnerAsync(
            query.OwnerId,
            page,
            pageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
