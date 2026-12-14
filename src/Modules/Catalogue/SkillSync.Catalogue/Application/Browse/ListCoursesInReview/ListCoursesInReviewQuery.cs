using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Browse.ListCoursesInReview;

internal sealed record ListCoursesInReviewQuery(
    int Page,
    int PageSize) : IQuery<PagedResult<CourseListItemResponse>>;
