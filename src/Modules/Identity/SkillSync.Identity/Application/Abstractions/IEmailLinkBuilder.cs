namespace SkillSync.Identity.Application.Abstractions;

internal interface IEmailLinkBuilder
{
    string BuildEmailConfirmationLink(Guid userId, string encodedToken);

    string BuildPasswordResetLink(string email, string encodedToken);
}
