using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue.Endpoints;

internal static class CreateVideoUploadLinkEndpoint
{
    internal static RouteGroupBuilder MapCreateVideoUploadLinkEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/{courseId:guid}/lessons/{lessonId:guid}/video/upload-link", UploadLinkAsync)
            .RequireAuthorization(Policies.RequireInstructorRole)
            .AddEndpointFilter(resultFilter)
            .WithName("CreateVideoUploadLink");

        return group;
    }

    private static async Task<Result<RequestVideoUploadResponse>> UploadLinkAsync(
        Guid courseId,
        Guid lessonId,
        [FromBody] CreateVideoUploadLinkRequest request,
        ClaimsPrincipal user,
        ICommandHandler<RequestVideoUploadCommand, RequestVideoUploadResponse> handler,
        CancellationToken cancellationToken)
    {
        var instructorId = user.GetUserId();

        if (instructorId is null)
            return Result.Failure<RequestVideoUploadResponse>(CatalogueErrors.MissingSubject);

        return await handler.Handle(
            new RequestVideoUploadCommand(
                courseId,
                lessonId,
                instructorId.Value,
                request.FileType,
                request.FileSizeBytes),
            cancellationToken);
    }
}
