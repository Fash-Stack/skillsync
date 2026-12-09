namespace SkillSync.Identity.Infrastructure.Email;

internal static class EmailTemplates
{
    public static (string Subject, string Body) EmailConfirmation(string link)
    {
        return (
            "Confirm your SkillSync email",
            $"<p>Confirm your email by opening this link:</p>" +
            $"<p><a href=\"{link}\">Confirm email</a></p>" +
            "<p>This link expires in 3 hours.</p>");
    }

    public static (string Subject, string Body) PasswordReset(string link)
    {
        return (
            "Reset your SkillSync password",
            $"<p>Reset your password by opening this link:</p>" +
            $"<p><a href=\"{link}\">Reset password</a></p>" +
            "<p>This link expires in 3 hours. " +
            "If you did not request this, you can ignore this email.</p>");
    }
}
