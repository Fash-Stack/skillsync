using System.Text;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Endpoints;

// Status codes for Mux (retries for 24h unless we answer 2xx):
//   401 bad signature, 503 temporary error (Mux retries), 200 unknown
//   lesson/event/duplicate, 500 other failure, 413 body too large.
internal static class VideoWebhookEndpoint
{
    private const int MaxBodyBytes = 1_000_000;

    private static readonly Action<ILogger, Exception?> ProcessingFailed = LoggerMessage.Define(
        LogLevel.Error,
        new EventId(1, "VideoWebhookProcessingFailed"),
        "Mux webhook processing failed.");

    internal static RouteGroupBuilder MapVideoWebhookEndpoint(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        _ = resultFilter;

        var videoGroup = endpoints.MapGroup("/video")
            .WithTags("Catalogue");

        videoGroup.MapPost("/webhook", HandleAsync)
            .AllowAnonymous()
            .RequireRateLimiting(CatalogueModule.VideoWebhookRateLimitPolicy)
            .WithName("VideoWebhook");

        return videoGroup;
    }

    private static async Task<IResult> HandleAsync(
        HttpContext httpContext,
        ICommandHandler<HandleVideoWebhookCommand> handler,
        CancellationToken cancellationToken)
    {
        var request = httpContext.Request;
        var logger = httpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("SkillSync.Catalogue.Endpoints.VideoWebhook");

        if (request.ContentLength > MaxBodyBytes)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var rawBody = await ReadBodyAsync(request, cancellationToken);

        if (rawBody is null)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        var signature = request.Headers["Mux-Signature"].ToString();
        var body = Encoding.UTF8.GetString(rawBody);

        Result result;

        try
        {
            result = await handler.Handle(
                new HandleVideoWebhookCommand(signature, body),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            ProcessingFailed(logger, exception);
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }

        if (result.IsSuccess)
            return Results.Ok();

        if (result.Error == CatalogueErrors.InvalidWebhookSignature)
            return Results.StatusCode(StatusCodes.Status401Unauthorized);

        if (result.Error == CatalogueErrors.ConcurrencyConflict ||
            result.Error == CatalogueErrors.TemporaryWebhookFailure)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        ProcessingFailed(logger, null);
        return Results.StatusCode(StatusCodes.Status500InternalServerError);
    }

    private static async Task<byte[]?> ReadBodyAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        int read;

        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
                return null;

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}
