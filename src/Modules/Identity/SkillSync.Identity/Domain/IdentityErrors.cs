using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Domain;

internal static class IdentityErrors
{
    public static readonly DomainError DuplicateEmail = DomainError.Conflict(
        "Identity.DuplicateEmail",
        "An account with this email already exists.");

    public static readonly DomainError InvalidEmail = DomainError.Validation(
        "Identity.InvalidEmail",
        "A valid email address is required.");

    public static readonly DomainError InvalidDisplayName = DomainError.Validation(
        "Identity.InvalidDisplayName",
        "A display name of 1 to 100 characters is required and must not contain HTML.");

    public static readonly DomainError WeakPassword = DomainError.Validation(
        "Identity.WeakPassword",
        "Password must contain at least 8 characters, including uppercase and lowercase letters, a digit, and a special character.");

    public static readonly DomainError MissingSubject = DomainError.Unauthorized(
        "Identity.MissingSubject",
        "The request has no valid user identity.");

    public static readonly DomainError UserNotFound = DomainError.NotFound(
        "Identity.UserNotFound",
        "The requested user could not be found.");

    public static readonly DomainError InvalidCredentials = DomainError.Unauthorized(
        "Identity.InvalidCredentials",
        "The supplied credentials are invalid");

    public static readonly DomainError AccountLocked = DomainError.Unauthorized(
        "Identity.AccountLocked",
        "This account is temporarily locked.");

    public static readonly DomainError EmailNotConfirmed = DomainError.Unauthorized(
        "Identity.EmailNotConfirmed",
        "Confirm your email address before signing in.");

    public static readonly DomainError InvalidEmailConfirmationLink = DomainError.Validation(
        "Identity.InvalidEmailConfirmationLink",
        "The confirmation link is not valid.");

    public static readonly DomainError InvalidPasswordResetLink = DomainError.Validation(
        "Identity.InvalidPasswordResetLink",
        "The password reset link is not valid.");

    public static readonly DomainError UserCreationFailed = DomainError.Failure(
        "Identity.UserCreationFailed",
        "The account creation failed.");

    public static readonly DomainError RoleAssignmentFailed = DomainError.Failure(
        "Identity.RoleAssignmentFailed",
        "The requested role could not be assigned.");

    public static readonly DomainError RoleRetrievalFailed = DomainError.Failure(
        "Identity.RoleRetrievalFailed",
        "The user's roles could not be retrieved.");

    public static readonly DomainError InvalidRefreshToken = DomainError.Unauthorized(
        "Identity.InvalidRefreshToken",
        "The supplied refresh token is invalid or no longer active.");
}
