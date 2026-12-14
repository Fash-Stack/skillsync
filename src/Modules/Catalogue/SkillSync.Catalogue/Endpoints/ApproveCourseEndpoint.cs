using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.ApproveCourse;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class ApproveCourseEndpoint
{
    internal static RouteGroupBuilder MapApproveCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/approve", ApproveAsync)
            .RequireAuthorization(Policies.RequireAdminRole)
            .AddEndpointFilter(resultFilter)
            .WithName("ApproveCourse");

        return group;
    }

    private static async Task<Result> ApproveAsync(
        Guid courseId,
        ICommandHandler<ApproveCourseCommand> handler,
        CancellationToken cancellationToken) =>
        await handler.Handle(
            new ApproveCourseCommand(courseId),
            cancellationToken);
}
