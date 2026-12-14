using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class GetPublishedCourseEndpoint
{
    internal static RouteGroupBuilder MapGetPublishedCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/{courseId:guid}", GetAsync)
            .AllowAnonymous()
            // Owner/Admin-only fields live in this response. Never let a
            // shared cache store it and show them to another user.
            .AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(context);
            })
            .AddEndpointFilter(resultFilter)
            .WithName("GetPublishedCourse");

        return group;
    }

    private static Task<Result<CourseDetailResponse>> GetAsync(
        Guid courseId,
        ClaimsPrincipal user,
        IQueryHandler<GetPublishedCourseQuery, CourseDetailResponse> handler,
        CancellationToken cancellationToken) =>
        handler.Handle(
            new GetPublishedCourseQuery(
                courseId,
                user.GetUserId(),
                user.HasClaim("role", Roles.Admin)),
            cancellationToken);
}
