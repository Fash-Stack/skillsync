using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Sections;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class MoveSectionEndpoint
{
    internal static RouteGroupBuilder MapMoveSectionEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPut("/{courseId:guid}/sections/{sectionId:guid}/position", MoveAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("MoveSection");

        return group;
    }

    private static async Task<Result> MoveAsync(
        Guid courseId,
        Guid sectionId,
        [FromBody] MoveSectionRequest request,
        ClaimsPrincipal user,
        ICommandHandler<MoveSectionCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new MoveSectionCommand(courseId, instructorId.Value, sectionId, request.NewPosition),
            cancellationToken);
    }
}

internal sealed record MoveSectionRequest(int NewPosition);
