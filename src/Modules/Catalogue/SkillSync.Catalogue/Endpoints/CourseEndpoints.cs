using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.CreateCourse;
using SkillSync.Catalogue.Application.DeleteCourse;
using SkillSync.Catalogue.Application.PublishCourse;
using SkillSync.Catalogue.Application.UnpublishCourse;
using SkillSync.Catalogue.Application.UpdateCourseDetails;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class CourseEndpoints
{
    internal static RouteGroupBuilder MapCourseEndpoints(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/", CreateAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("CreateCourse");

        group.MapPut("/{courseId:guid}", UpdateDetailsAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("UpdateCourseDetails");

        group.MapDelete("/{courseId:guid}", DeleteAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("DeleteCourse");

        group.MapPost("/{courseId:guid}/publish", PublishAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("PublishCourse");

        group.MapPost("/{courseId:guid}/unpublish", UnpublishAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("UnpublishCourse");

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

    private static async Task<Result> PublishAsync(
        Guid courseId,
        ClaimsPrincipal user,
        ICommandHandler<PublishCourseCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new PublishCourseCommand(courseId, instructorId.Value),
            cancellationToken);
    }

    private static async Task<Result> UnpublishAsync(
        Guid courseId,
        ClaimsPrincipal user,
        ICommandHandler<UnpublishCourseCommand> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new UnpublishCourseCommand(courseId, instructorId.Value),
            cancellationToken);
    }
}

internal sealed record CreateCourseRequest(
    string Title,
    long Price,
    string Currency,
    string Level,
    string Language);

internal sealed record UpdateCourseDetailsRequest(
    string Title,
    string? ShortDescription,
    long Price,
    string Currency,
    string Level,
    string Language);
