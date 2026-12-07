using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.UnpublishCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class UnpublishCourseEndpoint
{
    internal static RouteGroupBuilder MapUnpublishCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/unpublish", UnpublishAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("UnpublishCourse");

        return group;
    }

    private static async Task<Result> UnpublishAsync(
        Guid courseId,
        ClaimsPrincipal user,
        ICommandHandler<UnpublishCourseCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new UnpublishCourseCommand(courseId, instructorId.Value),
            cancellationToken);
    }
}
