using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Endpoints;

internal static class ListPublishedCoursesEndpoint
{
    internal static RouteGroupBuilder MapListPublishedCoursesEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/", ListAsync)
            .AllowAnonymous()
            .AddEndpointFilter(resultFilter)
            .WithName("ListPublishedCourses");

        return group;
    }

    private static Task<Result<PagedResult<CourseListItemResponse>>> ListAsync(
        IQueryHandler<ListPublishedCoursesQuery, PagedResult<CourseListItemResponse>> handler,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        handler.Handle(
            new ListPublishedCoursesQuery(page, pageSize),
            cancellationToken);
}
