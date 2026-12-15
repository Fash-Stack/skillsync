namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class EmailOptions
{
    public string Provider { get; set; } = "Fake";

    public string WebAppBaseUrl { get; set; } = string.Empty;

    public ResendOptions Resend { get; set; } = new();
}

internal sealed class ResendOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string From { get; set; } = string.Empty;
}
