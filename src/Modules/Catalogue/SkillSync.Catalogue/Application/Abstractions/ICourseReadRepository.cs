using SkillSync.Catalogue.Application.Browse.ListMyCourses;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal interface ICourseReadRepository
{
    Task<PagedResult<CourseListItemResponse>> ListPublishedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<PagedResult<MyCourseListItemResponse>> ListByOwnerAsync(
        Guid ownerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<PagedResult<CourseListItemResponse>> ListInReviewAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
