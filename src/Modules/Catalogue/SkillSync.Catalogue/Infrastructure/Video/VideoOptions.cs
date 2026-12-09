namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class VideoOptions
{
    public const string SectionName = "Video";

    public string Provider { get; init; } = "Fake";

    public string ApiKey { get; init; } = string.Empty;

    public string WebhookSigningSecret { get; init; } = string.Empty;

    public string CorsOrigin { get; init; } = string.Empty;
}
