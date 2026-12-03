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

internal static class RemoveSectionEndpoint
{
    internal static RouteGroupBuilder MapRemoveSectionEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapDelete("/{courseId:guid}/sections/{sectionId:guid}", RemoveAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("RemoveSection");

        return group;
    }

    private static async Task<Result> RemoveAsync(
        Guid courseId,
        Guid sectionId,
        ClaimsPrincipal user,
        ICommandHandler<RemoveSectionCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new RemoveSectionCommand(courseId, instructorId.Value, sectionId),
            cancellationToken);
    }
}
