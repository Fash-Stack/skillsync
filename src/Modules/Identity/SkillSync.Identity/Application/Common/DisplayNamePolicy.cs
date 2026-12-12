namespace SkillSync.Identity.Application.Common;

internal static class DisplayNamePolicy
{
    public const int MaxLength = 100;

    public static bool IsValid(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return false;

        var trimmed = displayName.Trim();

        return trimmed.Length <= MaxLength &&
            !trimmed.Any(char.IsControl) &&
            !trimmed.Contains('<') &&
            !trimmed.Contains('>');
    }

    public static string Normalize(string displayName) => displayName.Trim();
}
