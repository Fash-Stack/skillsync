using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.DeleteCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class DeleteCourseEndpoint
{
    internal static RouteGroupBuilder MapDeleteCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapDelete("/{courseId:guid}", DeleteAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("DeleteCourse");

        return group;
    }

    private static async Task<Result> DeleteAsync(
        Guid courseId,
        ClaimsPrincipal user,
        ICommandHandler<DeleteCourseCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new DeleteCourseCommand(courseId, instructorId.Value),
            cancellationToken);
    }
}
