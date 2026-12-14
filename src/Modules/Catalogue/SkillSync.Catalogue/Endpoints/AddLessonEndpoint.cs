using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Lessons;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class AddLessonEndpoint
{
    internal static RouteGroupBuilder MapAddLessonEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/sections/{sectionId:guid}/lessons", AddAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("AddLesson");

        return group;
    }

    private static async Task<Result<AddLessonResponse>> AddAsync(
        Guid courseId,
        Guid sectionId,
        [FromBody] AddLessonRequest request,
        ClaimsPrincipal user,
        ICommandHandler<AddLessonCommand, AddLessonResponse> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure<AddLessonResponse>(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new AddLessonCommand(
                courseId,
                instructorId.Value,
                sectionId,
                request.Title,
                request.Type,
                request.ContentLink,
                request.DurationMinutes,
                request.FreePreview,
                request.Position),
            cancellationToken);
    }
}

internal sealed record AddLessonRequest(
    string Title,
    string Type,
    string ContentLink,
    int DurationMinutes,
    bool FreePreview,
    int? Position);
