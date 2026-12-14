namespace SkillSync.Catalogue.Application.Abstractions;

internal sealed class VideoOptions
{
    public const string SectionName = "Video";

    public string Provider { get; init; } = "Fake";

    public string TokenId { get; init; } = string.Empty;

    public string TokenSecret { get; init; } = string.Empty;

    public string WebhookSigningSecret { get; init; } = string.Empty;

    public string CorsOrigin { get; init; } = string.Empty;

    public bool UseTestAssets { get; init; }

    public static readonly string[] DefaultAllowedFileTypes =
        ["video/mp4", "video/quicktime", "video/webm"];

    public string[] AllowedFileTypes { get; set; } = [.. DefaultAllowedFileTypes];

    public const long DefaultMaxUploadSizeBytes = 536_870_912;

    public long MaxUploadSizeBytes { get; init; } = DefaultMaxUploadSizeBytes;

    public int ProcessingTimeoutMinutes { get; init; } = 30;
}
