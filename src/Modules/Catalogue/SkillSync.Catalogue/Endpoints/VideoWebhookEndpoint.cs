using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Catalogue.Application.Video;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Endpoints;

internal static class VideoWebhookEndpoint
{
    internal static RouteGroupBuilder MapVideoWebhookEndpoint(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        var videoGroup = endpoints.MapGroup("/video")
            .WithTags("Catalogue");

        videoGroup.MapPost("/webhook", HandleAsync)
            .AllowAnonymous()
            .AddEndpointFilter(resultFilter)
            .WithName("VideoWebhook");

        return videoGroup;
    }

    private static async Task<Result> HandleAsync(
        HttpRequest request,
        ICommandHandler<HandleVideoWebhookCommand> handler,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body);

        var body = await reader.ReadToEndAsync(cancellationToken);
        var signature = request.Headers["Mux-Signature"].ToString();

        return await handler.Handle(
            new HandleVideoWebhookCommand(signature, body),
            cancellationToken);
    }
}
