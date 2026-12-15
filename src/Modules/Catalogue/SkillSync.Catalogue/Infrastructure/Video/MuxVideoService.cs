using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

// Real IDs only: the upload id comes from Mux here, the asset/playback ids
// arrive later via webhooks. No hashing: nothing is converted to a Guid.
internal sealed class MuxVideoService(
    HttpClient httpClient,
    IOptions<VideoOptions> options) : IVideoService
{
    public static readonly TimeSpan PlaybackLinkLifetime = TimeSpan.FromHours(1);

    public async Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        if (lessonId == Guid.Empty)
            return Result.Failure<VideoUploadTicket>(CatalogueErrors.LessonNotFound);

        var payload = new CreateUploadRequest(
            options.Value.CorsOrigin,
            new NewAssetSettings(
                ["public"],
                lessonId.ToString("D"),
                options.Value.UseTestAssets ? true : null));

        var response = await httpClient.PostAsJsonAsync("video/v1/uploads", payload, MuxJson.Options, cancellationToken);

        if (!response.IsSuccessStatusCode)
            return VideoProviderFailure<VideoUploadTicket>(response);

        var body = await response.Content
            .ReadFromJsonAsync<UploadResponse>(MuxJson.Options, cancellationToken);

        if (string.IsNullOrWhiteSpace(body?.Data?.Id) ||
            string.IsNullOrWhiteSpace(body.Data.Url))
        {
            return VideoProviderFailure<VideoUploadTicket>(response);
        }

        return Result.Success(new VideoUploadTicket(
            body.Data.Id,
            new Uri(body.Data.Url)));
    }

    // Public playback: the link is built from the stored playback id only.
    // The caller must check the lesson is a free preview before asking.
    public Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(string playbackId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            return Task.FromResult(Result.Failure<VideoPlaybackLink>(CatalogueErrors.VideoNotFound));

        var link = new VideoPlaybackLink(
            new Uri($"https://stream.mux.com/{Uri.EscapeDataString(playbackId.Trim())}.m3u8"),
            PlaybackLinkLifetime);

        return Task.FromResult(Result.Success(link));
    }

    public async Task<Result<VideoAssetState>> GetAssetStatusAsync(string assetId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assetId))
            return Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound);

        var response = await httpClient.GetAsync($"video/v1/assets/{Uri.EscapeDataString(assetId)}", cancellationToken);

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
            return Result.Success(new VideoAssetState(kind, null, null, null, assetId));

        var data = body!.Data!;

        // Mux does not report a reliable stored size here, so size stays null.
        return Result.Success(new VideoAssetState(
            VideoAssetStateKind.Ready,
            (int)Math.Round(data.Duration ?? 0),
            null,
            data.PlaybackIds?.FirstOrDefault()?.Id,
            assetId));
    }

    // Used when a lesson is still Uploading and has no asset id yet:
    // Mux uploads report status + asset_id once the file arrives.
    public async Task<Result<VideoAssetState>> GetUploadStatusAsync(string uploadId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(uploadId))
            return Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound);

        var response = await httpClient.GetAsync($"video/v1/uploads/{Uri.EscapeDataString(uploadId)}", cancellationToken);

        // A 404 means the upload no longer exists, so the lesson can never finish.
        // Report it as Failed so reconciliation frees the lesson for a new upload.
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return Result.Success(new VideoAssetState(VideoAssetStateKind.Failed, null, null, null, null));

        if (!response.IsSuccessStatusCode)
            return Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound);

        var body = await response.Content
            .ReadFromJsonAsync<UploadStatusResponse>(MuxJson.Options, cancellationToken);

        var data = body?.Data;
        var assetId = data?.AssetId;

        VideoAssetStateKind kind = data?.Status switch
        {
            "errored" or "cancelled" or "timed_out" => VideoAssetStateKind.Failed,
            "asset_created" when !string.IsNullOrWhiteSpace(assetId) => VideoAssetStateKind.Processing,
            _ => VideoAssetStateKind.Unknown
        };

        if (kind == VideoAssetStateKind.Failed || kind == VideoAssetStateKind.Unknown)
            return Result.Success(new VideoAssetState(kind, null, null, null, assetId));

        // The asset exists but may not be ready yet: ask the asset endpoint.
        var assetStatus = await GetAssetStatusAsync(assetId!, cancellationToken);

        return assetStatus.IsSuccess
            ? assetStatus
            : Result.Success(new VideoAssetState(VideoAssetStateKind.Processing, null, null, null, assetId));
    }

    // Mux only cancels an upload that is still waiting; otherwise it returns 403.
    // Callers treat any failure as non-fatal.
    public async Task<Result> CancelUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(uploadId))
            return Result.Failure(CatalogueErrors.VideoNotFound);

        var response = await httpClient.PutAsync(
            $"video/v1/uploads/{Uri.EscapeDataString(uploadId)}/cancel",
            null,
            cancellationToken);

        if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return Result.Success();

        return VideoProviderFailure(response);
    }

    public async Task<Result> DeleteVideoAsync(string assetId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assetId))
            return Result.Failure(CatalogueErrors.VideoNotFound);

        var response = await httpClient.DeleteAsync($"video/v1/assets/{Uri.EscapeDataString(assetId)}", cancellationToken);

        if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return Result.Success();

        return VideoProviderFailure(response);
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

    private sealed record NewAssetSettings(
        [property: JsonPropertyName("playback_policy")] string[] PlaybackPolicy,
        [property: JsonPropertyName("passthrough")] string Passthrough,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        [property: JsonPropertyName("test")] bool? Test);

    private sealed record UploadResponse(UploadData? Data);

    private sealed record UploadData(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("url")] string? Url);

    private sealed record UploadStatusResponse(UploadStatusData? Data);

    private sealed record UploadStatusData(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("asset_id")] string? AssetId);

    private sealed record AssetStatusResponse(AssetStatusData? Data);

    private sealed record AssetStatusData(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("duration")] double? Duration,
        [property: JsonPropertyName("playback_ids")] List<PlaybackId>? PlaybackIds);

    private sealed record PlaybackId([property: JsonPropertyName("id")] string Id);
}
