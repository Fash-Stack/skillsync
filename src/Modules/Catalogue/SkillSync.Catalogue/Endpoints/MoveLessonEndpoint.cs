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

internal static class MoveLessonEndpoint
{
    internal static RouteGroupBuilder MapMoveLessonEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPut("/{courseId:guid}/sections/{sectionId:guid}/lessons/{lessonId:guid}/position", MoveAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("MoveLesson");

        return group;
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

internal sealed record MoveLessonRequest(int NewPosition);
