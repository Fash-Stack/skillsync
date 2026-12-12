using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.CreateCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class CreateCourseEndpoint
{
    internal static RouteGroupBuilder MapCreateCourseEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/", CreateAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("CreateCourse");

        return group;
    }

    private static async Task<Result<CreateCourseResponse>> CreateAsync(
        [FromBody] CreateCourseRequest request,
        ClaimsPrincipal user,
        ICommandHandler<CreateCourseCommand, CreateCourseResponse> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure<CreateCourseResponse>(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new CreateCourseCommand(
                instructorId.Value,
                request.Title,
                request.Price,
                request.Currency,
                request.Level,
                request.Language),
            cancellationToken);
    }
}

internal sealed record CreateCourseRequest(
    string Title,
    long Price,
    string Currency,
    string Level,
    string Language);
