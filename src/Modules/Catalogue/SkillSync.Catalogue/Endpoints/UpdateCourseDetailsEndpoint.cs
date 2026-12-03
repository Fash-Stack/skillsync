using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.UpdateCourseDetails;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class UpdateCourseDetailsEndpoint
{
    internal static RouteGroupBuilder MapUpdateCourseDetailsEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPut("/{courseId:guid}", UpdateDetailsAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("UpdateCourseDetails");

        return group;
    }

    private static async Task<Result> UpdateDetailsAsync(
        Guid courseId,
        [FromBody] UpdateCourseDetailsRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdateCourseDetailsCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new UpdateCourseDetailsCommand(
                courseId,
                instructorId.Value,
                request.Title,
                request.ShortDescription,
                request.Price,
                request.Currency,
                request.Level,
                request.Language),
            cancellationToken);
    }
}

internal sealed record UpdateCourseDetailsRequest(
    string Title,
    string? ShortDescription,
    long Price,
    string Currency,
    string Level,
    string Language);
