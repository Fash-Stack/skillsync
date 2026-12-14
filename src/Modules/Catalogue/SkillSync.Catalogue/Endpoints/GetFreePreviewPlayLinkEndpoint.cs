using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Video;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Endpoints;

internal static class GetFreePreviewPlayLinkEndpoint
{
    internal static RouteGroupBuilder MapGetFreePreviewPlayLinkEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/{courseId:guid}/lessons/{lessonId:guid}/video/preview-play", PreviewPlayAsync)
            .AllowAnonymous()
            .AddEndpointFilter(resultFilter)
            .WithName("GetFreePreviewPlayLink");

        return group;
    }

    private static Task<Result<FreePreviewPlayLinkResponse>> PreviewPlayAsync(
        Guid courseId,
        Guid lessonId,
        IQueryHandler<GetFreePreviewPlayLinkQuery, FreePreviewPlayLinkResponse> handler,
        CancellationToken cancellationToken) =>
        handler.Handle(
            new GetFreePreviewPlayLinkQuery(courseId, lessonId),
            cancellationToken);
}
