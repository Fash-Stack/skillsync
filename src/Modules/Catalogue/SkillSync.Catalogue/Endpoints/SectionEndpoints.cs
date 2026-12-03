using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Sections;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Endpoints;

internal static class SectionEndpoints
{
    internal static RouteGroupBuilder MapSectionEndpoints(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/sections", AddAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("AddSection");

        group.MapDelete("/{courseId:guid}/sections/{sectionId:guid}", RemoveAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("RemoveSection");

        group.MapPut("/{courseId:guid}/sections/{sectionId:guid}/position", MoveAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("MoveSection");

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

internal sealed record AddSectionRequest(string Title, int? Position);

internal sealed record MoveSectionRequest(int NewPosition);
