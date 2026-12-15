using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.ReturnCourse;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class ReturnCourseEndpoint
{
    internal static RouteGroupBuilder MapReturnCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/return", ReturnAsync)
            .RequireAuthorization(Policies.RequireAdminRole)
            .AddEndpointFilter(resultFilter)
            .WithName("ReturnCourse");

        return group;
    }

    private static async Task<Result> ReturnAsync(
        Guid courseId,
        ReturnCourseRequest request,
        ICommandHandler<ReturnCourseCommand> handler,
        CancellationToken cancellationToken) =>
        await handler.Handle(
            new ReturnCourseCommand(courseId, request.Reason),
            cancellationToken);
}

internal sealed record ReturnCourseRequest(string Reason);
