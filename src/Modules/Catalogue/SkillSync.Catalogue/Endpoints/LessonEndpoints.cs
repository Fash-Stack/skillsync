using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Lessons;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Endpoints;

internal static class LessonEndpoints
{
    internal static RouteGroupBuilder MapLessonEndpoints(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/sections/{sectionId:guid}/lessons", AddAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("AddLesson");

        group.MapDelete("/{courseId:guid}/sections/{sectionId:guid}/lessons/{lessonId:guid}", RemoveAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("RemoveLesson");

        group.MapPut("/{courseId:guid}/sections/{sectionId:guid}/lessons/{lessonId:guid}/position", MoveAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("MoveLesson");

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

    private static async Task<Result> RemoveAsync(
        Guid courseId,
        Guid sectionId,
        Guid lessonId,
        ClaimsPrincipal user,
        ICommandHandler<RemoveLessonCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new RemoveLessonCommand(courseId, instructorId.Value, sectionId, lessonId),
            cancellationToken);
    }

    private static async Task<Result> MoveAsync(
        Guid courseId,
        Guid sectionId,
        Guid lessonId,
        [FromBody] MoveLessonRequest request,
        ClaimsPrincipal user,
        ICommandHandler<MoveLessonCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new MoveLessonCommand(courseId, instructorId.Value, sectionId, lessonId, request.NewPosition),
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

internal sealed record MoveLessonRequest(int NewPosition);
