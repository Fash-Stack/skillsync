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

internal static class AddSectionEndpoint
{
    internal static RouteGroupBuilder MapAddSectionEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/sections", AddAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("AddSection");

        return group;
    }

    private static async Task<Result<AddSectionResponse>> AddAsync(
        Guid courseId,
        [FromBody] AddSectionRequest request,
        ClaimsPrincipal user,
        ICommandHandler<AddSectionCommand, AddSectionResponse> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure<AddSectionResponse>(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new AddSectionCommand(courseId, instructorId.Value, request.Title, request.Position),
            cancellationToken);
    }
}

internal sealed record AddSectionRequest(string Title, int? Position);
