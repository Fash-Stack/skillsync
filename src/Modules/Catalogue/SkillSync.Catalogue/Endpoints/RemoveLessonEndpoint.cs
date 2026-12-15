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

internal static class RemoveLessonEndpoint
{
    internal static RouteGroupBuilder MapRemoveLessonEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapDelete("/{courseId:guid}/sections/{sectionId:guid}/lessons/{lessonId:guid}", RemoveAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("RemoveLesson");

        return group;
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
}
