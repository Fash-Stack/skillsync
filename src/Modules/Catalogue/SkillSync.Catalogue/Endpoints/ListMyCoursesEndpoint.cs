using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Browse.ListMyCourses;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class ListMyCoursesEndpoint
{
    internal static RouteGroupBuilder MapListMyCoursesEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/mine", ListAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("ListMyCourses");

        return group;
    }

    private static Task<Result<PagedResult<CourseListItemResponse>>> ListAsync(
        ClaimsPrincipal user,
        IQueryHandler<ListMyCoursesQuery, PagedResult<CourseListItemResponse>> handler,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Task.FromResult(Result.Failure<PagedResult<CourseListItemResponse>>(
                CatalogueErrors.MissingSubject));

        return handler.Handle(
            new ListMyCoursesQuery(page, pageSize, instructorId.Value),
            cancellationToken);
    }
}
