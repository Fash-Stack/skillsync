using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

// Stub against Mux's REST API: creates a direct upload, resolves a (unsigned)
// playback URL, deletes assets. Signed playback and full error mapping are TODO.
internal sealed class MuxVideoService(
    HttpClient httpClient,
    IOptions<VideoOptions> options) : IVideoService
{
    public static readonly TimeSpan PlaybackLinkLifetime = TimeSpan.FromHours(1);

    public async Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        var payload = new CreateUploadRequest(
            options.Value.CorsOrigin,
            new NewAssetSettings(["public"]));

        var response = await httpClient.PostAsJsonAsync("video/v1/uploads", payload, MuxJson.Options, cancellationToken);

        if (!response.IsSuccessStatusCode)
            return VideoProviderFailure<VideoUploadTicket>(response);

        var body = await response.Content
            .ReadFromJsonAsync<UploadResponse>(MuxJson.Options, cancellationToken);

        if (body?.Data is null)
            return VideoProviderFailure<VideoUploadTicket>(response);

        // The upload id is stored on the lesson; the real asset id arrives
        // later via the webhook once Mux has processed the upload.
        return Result.Success(new VideoUploadTicket(
            ToDeterministicGuid(body.Data.Id),
            new Uri(body.Data.Url)));
    }

    public async Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(Guid assetId, CancellationToken cancellationToken)
    {
        var response = await httpClient.GetAsync($"video/v1/assets/{assetId}", cancellationToken);

        if (!response.IsSuccessStatusCode)
            return Result.Failure<VideoPlaybackLink>(CatalogueErrors.VideoNotFound);

        var body = await response.Content
            .ReadFromJsonAsync<AssetResponse>(MuxJson.Options, cancellationToken);

        var playbackId = body?.Data?.PlaybackIds?.FirstOrDefault()?.Id;

        if (playbackId is null)
            return Result.Failure<VideoPlaybackLink>(CatalogueErrors.VideoNotFound);

        return Result.Success(new VideoPlaybackLink(
            new Uri($"https://stream.mux.com/{playbackId}.m3u8"),
            PlaybackLinkLifetime));
    }

    public async Task<Result<VideoAssetState>> GetAssetStatusAsync(Guid assetId, CancellationToken cancellationToken)
    {
        var response = await httpClient.GetAsync($"video/v1/assets/{assetId}", cancellationToken);

        if (!response.IsSuccessStatusCode)
            return Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound);

        var body = await response.Content
            .ReadFromJsonAsync<AssetStatusResponse>(MuxJson.Options, cancellationToken);

        var status = body?.Data?.Status;

        VideoAssetStateKind kind = status switch
        {
            "ready" => VideoAssetStateKind.Ready,
            "errored" => VideoAssetStateKind.Failed,
            _ => VideoAssetStateKind.Processing
        };

        if (kind != VideoAssetStateKind.Ready)
            return Result.Success(new VideoAssetState(kind, null, null));

        var data = body!.Data!;

        return Result.Success(new VideoAssetState(
            VideoAssetStateKind.Ready,
            (int)Math.Round(data.Duration ?? 0),
            0));
    }

    public async Task<Result> DeleteVideoAsync(Guid assetId, CancellationToken cancellationToken)
    {
        var response = await httpClient.DeleteAsync($"video/v1/assets/{assetId}", cancellationToken);

        if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return Result.Success();

        return VideoProviderFailure(response);
    }

    internal static Guid ToDeterministicGuid(string providerId)
    {
        if (Guid.TryParse(providerId, out var guid))
            return guid;

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(providerId));

        return new Guid(hash.AsSpan(0, 16));
    }

    private static Result<T> VideoProviderFailure<T>(HttpResponseMessage response) where T : notnull
    {
        var error = DomainError.Problem(
            "Catalogue.VideoProviderError",
            $"The video provider returned status {(int)response.StatusCode}.");

        return Result.Failure<T>(error);
    }

    private static Result VideoProviderFailure(HttpResponseMessage response)
    {
        var error = DomainError.Problem(
            "Catalogue.VideoProviderError",
            $"The video provider returned status {(int)response.StatusCode}.");

        return Result.Failure(error);
    }

    private static class MuxJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };
    }

    private sealed record CreateUploadRequest(
        [property: JsonPropertyName("cors_origin")] string CorsOrigin,
        [property: JsonPropertyName("new_asset_settings")] NewAssetSettings NewAssetSettings);

    private sealed record NewAssetSettings([property: JsonPropertyName("playback_policy")] string[] PlaybackPolicy);

    private sealed record UploadResponse(UploadData? Data);

    private sealed record UploadData(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("url")] string Url);

    private sealed record AssetResponse(AssetData? Data);

    private sealed record AssetData(
        [property: JsonPropertyName("playback_ids")] List<PlaybackId>? PlaybackIds);

    private sealed record AssetStatusResponse(AssetStatusData? Data);

    private sealed record AssetStatusData(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("duration")] double? Duration);

    private sealed record PlaybackId([property: JsonPropertyName("id")] string Id);
}
