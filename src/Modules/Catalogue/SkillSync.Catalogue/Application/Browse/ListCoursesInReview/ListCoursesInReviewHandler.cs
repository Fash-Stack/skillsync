using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Browse.ListCoursesInReview;

internal sealed class ListCoursesInReviewHandler(
    ICourseReadRepository courseReadRepository)
    : IQueryHandler<ListCoursesInReviewQuery, PagedResult<CourseListItemResponse>>
{
    private const int MaxPageSize = 100;

    public async Task<Result<PagedResult<CourseListItemResponse>>> Handle(
        ListCoursesInReviewQuery query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

        var result = await courseReadRepository.ListInReviewAsync(
            page,
            pageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
