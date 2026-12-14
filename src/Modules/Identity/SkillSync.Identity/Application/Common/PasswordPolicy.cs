namespace SkillSync.Identity.Application.Common;

internal static class PasswordPolicy
{
    public const int MinimumLength = 8;

    public static bool IsValid(string? password)
    {
        return !string.IsNullOrWhiteSpace(password) &&
            password.Length >= MinimumLength &&
            password.Any(char.IsUpper) &&
            password.Any(char.IsLower) &&
            password.Any(char.IsDigit) &&
            password.Any(character => !char.IsLetterOrDigit(character));
    }
}
