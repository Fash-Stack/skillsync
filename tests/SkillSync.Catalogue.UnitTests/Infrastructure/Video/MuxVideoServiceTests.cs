using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

namespace SkillSync.Catalogue.UnitTests.Infrastructure.Video;

public class MuxVideoServiceTests
{
    private const string CorsOrigin = "https://app.example.com";

    [Fact]
    public async Task CreateUploadAsync_SendsPassthroughCorsPlaybackPolicyAndTestFlag()
    {
        var lessonId = Guid.NewGuid();
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.OK,
            """{"data":{"id":"upload_real_1","url":"https://upload.mux.com/upload_real_1"}}"""));
        var service = CreateService(handler, useTestAssets: true);

        var result = await service.CreateUploadAsync(lessonId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("upload_real_1", result.Value.UploadId);
        Assert.Equal("https://upload.mux.com/upload_real_1", result.Value.UploadUrl.ToString());

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.mux.com/video/v1/uploads", handler.Uri);

        using var document = JsonDocument.Parse(handler.Body!);
        var root = document.RootElement;
        Assert.Equal(CorsOrigin, root.GetProperty("cors_origin").GetString());
        Assert.Equal(lessonId.ToString("D"), root.GetProperty("new_asset_settings").GetProperty("passthrough").GetString());
        Assert.Equal("public", root.GetProperty("new_asset_settings").GetProperty("playback_policy")[0].GetString());
        Assert.True(root.GetProperty("new_asset_settings").GetProperty("test").GetBoolean());

        var expectedAuth = Convert.ToBase64String(Encoding.UTF8.GetBytes("token-id:token-secret"));
        Assert.Equal($"Basic {expectedAuth}", handler.Authorization);
    }

    [Fact]
    public async Task CreateUploadAsync_WithoutTestAssets_OmitsTestFlag()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.OK,
            """{"data":{"id":"upload_real_1","url":"https://upload.mux.com/upload_real_1"}}"""));
        var service = CreateService(handler, useTestAssets: false);

        var result = await service.CreateUploadAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        using var document = JsonDocument.Parse(handler.Body!);
        Assert.False(document.RootElement.GetProperty("new_asset_settings").TryGetProperty("test", out _));
    }

    [Fact]
    public async Task CreateUploadAsync_WhenProviderFails_ReturnsFailure()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.BadGateway, """{}"""));
        var service = CreateService(handler);

        var result = await service.CreateUploadAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task GetPlayLinkAsync_BuildsPublicStreamUrlFromPlaybackIdWithoutHttpCall()
    {
        var handler = new StubHandler(_ => throw new InvalidOperationException("must not be called"));
        var service = CreateService(handler);

        var result = await service.GetPlayLinkAsync("playback_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://stream.mux.com/playback_real_1.m3u8", result.Value.PlayUrl.ToString());
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task GetAssetStatusAsync_WhenReady_ParsesDurationAndPlaybackIdWithNullSize()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.OK,
            """{"data":{"id":"asset_real_1","status":"ready","duration":95.4,"playback_ids":[{"id":"playback_real_1","policy":"public"}]}}"""));
        var service = CreateService(handler);

        var result = await service.GetAssetStatusAsync("asset_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoAssetStateKind.Ready, result.Value.Kind);
        Assert.Equal(95, result.Value.LengthSeconds);
        Assert.Null(result.Value.SizeBytes);
        Assert.Equal("playback_real_1", result.Value.PlaybackId);
        Assert.Equal("https://api.mux.com/video/v1/assets/asset_real_1", handler.Uri);
    }

    [Fact]
    public async Task GetAssetStatusAsync_WhenErrored_ReturnsFailed()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.OK,
            """{"data":{"id":"asset_real_1","status":"errored"}}"""));
        var service = CreateService(handler);

        var result = await service.GetAssetStatusAsync("asset_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoAssetStateKind.Failed, result.Value.Kind);
    }

    [Fact]
    public async Task DeleteVideoAsync_UsesRealAssetIdInPath()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.NoContent, string.Empty));
        var service = CreateService(handler);

        var result = await service.DeleteVideoAsync("asset_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Delete, handler.Method);
        Assert.Equal("https://api.mux.com/video/v1/assets/asset_real_1", handler.Uri);
    }

    [Fact]
    public async Task GetUploadStatusAsync_WhenAssetCreated_FetchesAssetAndReturnsReadyState()
    {
        var handler = new StubHandler(request =>
            request.RequestUri!.ToString().Contains("/uploads/", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.OK,
                    """{"data":{"id":"upload_real_1","status":"asset_created","asset_id":"asset_real_1"}}""")
                : JsonResponse(HttpStatusCode.OK,
                    """{"data":{"id":"asset_real_1","status":"ready","duration":42.0,"playback_ids":[{"id":"playback_real_1"}]}}"""));
        var service = CreateService(handler);

        var result = await service.GetUploadStatusAsync("upload_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoAssetStateKind.Ready, result.Value.Kind);
        Assert.Equal("asset_real_1", result.Value.AssetId);
        Assert.Equal("playback_real_1", result.Value.PlaybackId);
        Assert.Equal(42, result.Value.LengthSeconds);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task GetUploadStatusAsync_WhenTimedOut_ReturnsFailedWithoutAssetCall()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.OK,
            """{"data":{"id":"upload_real_1","status":"timed_out"}}"""));
        var service = CreateService(handler);

        var result = await service.GetUploadStatusAsync("upload_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoAssetStateKind.Failed, result.Value.Kind);
        Assert.Equal("https://api.mux.com/video/v1/uploads/upload_real_1", handler.Uri);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task GetUploadStatusAsync_WhenUploadIsGone_ReturnsFailed()
    {
        var handler = new StubHandler(_ => JsonResponse(
            HttpStatusCode.NotFound,
            """{"error":{"message":"not found"}}"""));
        var service = CreateService(handler);

        var result = await service.GetUploadStatusAsync("upload_gone", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoAssetStateKind.Failed, result.Value.Kind);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task CancelUploadAsync_UsesPutOnTheCancelPath()
    {
        var handler = new StubHandler(_ => JsonResponse(
            HttpStatusCode.OK,
            """{"data":{"id":"upload_real_1","status":"cancelled"}}"""));
        var service = CreateService(handler);

        var result = await service.CancelUploadAsync("upload_real_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Put, handler.Method);
        Assert.Equal("https://api.mux.com/video/v1/uploads/upload_real_1/cancel", handler.Uri);
    }

    [Fact]
    public async Task CancelUploadAsync_WhenMuxReturns403_ReturnsFailure()
    {
        var handler = new StubHandler(_ => JsonResponse(HttpStatusCode.Forbidden, """{}"""));
        var service = CreateService(handler);

        var result = await service.CancelUploadAsync("upload_real_1", CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task FakeGetUploadStatusAsync_ReturnsStableFakeAssetAndPlaybackIds()
    {
        var lessonId = Guid.NewGuid();
        var service = new FakeVideoService();

        var result = await service.GetUploadStatusAsync(
            FakeVideoService.UploadIdFor(lessonId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoAssetStateKind.Ready, result.Value.Kind);
        Assert.Equal(FakeVideoService.AssetIdFor(lessonId), result.Value.AssetId);
        Assert.Equal(FakeVideoService.PlaybackIdFor(lessonId), result.Value.PlaybackId);
    }

    private static MuxVideoService CreateService(StubHandler handler, bool useTestAssets = false)
    {
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.mux.com/")
        };
        var basicToken = Convert.ToBase64String(Encoding.UTF8.GetBytes("token-id:token-secret"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basicToken);

        var options = Options.Create(new VideoOptions
        {
            CorsOrigin = CorsOrigin,
            UseTestAssets = useTestAssets
        });

        return new MuxVideoService(client, options);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        public HttpMethod? Method { get; private set; }

        public string? Uri { get; private set; }

        public string? Body { get; private set; }

        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            Method = request.Method;
            Uri = request.RequestUri?.ToString();
            Authorization = request.Headers.Authorization?.ToString();
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            return responder(request);
        }
    }
}
