using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Browse.ListCoursesInReview;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class ListCoursesInReviewEndpoint
{
    internal static RouteGroupBuilder MapListCoursesInReviewEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/review", ListAsync)
            .RequireAuthorization(Policies.RequireAdminRole)
            .AddEndpointFilter(resultFilter)
            .WithName("ListCoursesInReview");

        return group;
    }

    private static Task<Result<PagedResult<CourseListItemResponse>>> ListAsync(
        IQueryHandler<ListCoursesInReviewQuery, PagedResult<CourseListItemResponse>> handler,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        handler.Handle(
            new ListCoursesInReviewQuery(page, pageSize),
            cancellationToken);
}
