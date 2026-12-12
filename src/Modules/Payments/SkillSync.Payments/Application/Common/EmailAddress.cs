namespace SkillSync.Payments.Application.Common;

internal static class EmailAddress
{
    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254)
        {
            return false;
        }

        if (email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var atIndex = email.IndexOf('@');

        if (atIndex <= 0 || atIndex != email.LastIndexOf('@') ||
            atIndex == email.Length - 1)
        {
            return false;
        }

        var domain = email[(atIndex + 1)..];

        return domain.Contains('.') &&
               !domain.StartsWith('.') &&
               !domain.EndsWith('.');
    }
}
