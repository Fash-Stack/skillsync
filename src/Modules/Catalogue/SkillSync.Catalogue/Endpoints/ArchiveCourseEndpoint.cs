using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.ArchiveCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class ArchiveCourseEndpoint
{
    internal static RouteGroupBuilder MapArchiveCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/archive", ArchiveAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("ArchiveCourse");

        return group;
    }

    private static async Task<Result> ArchiveAsync(
        Guid courseId,
        ClaimsPrincipal user,
        ICommandHandler<ArchiveCourseCommand> handler,
        CancellationToken cancellationToken)
    {
        var actorId = user.GetUserId();

        if (actorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new ArchiveCourseCommand(courseId, actorId.Value, user.HasClaim("role", Roles.Admin)),
            cancellationToken);
    }
}
