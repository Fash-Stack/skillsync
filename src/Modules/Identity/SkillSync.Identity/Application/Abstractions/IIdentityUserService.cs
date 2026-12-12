using SkillSync.Identity.Application.Common;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.Abstractions;

internal interface IIdentityUserService
{
    Task<Result<Guid>> CreateUserAsync(
        string email,
        string password,
        string displayName,
        string role,
        CancellationToken cancellationToken);

    Task<Result<UserProfile>> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result<Guid>> FindUserByEmailAsync(
        string email,
        CancellationToken cancellationToken);

    Task<Result<UserEmailState>> GetEmailStateAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result<UserEmailState>> FindEmailStateByEmailAsync(
        string email,
        CancellationToken cancellationToken);

    Task<Result<bool>> CheckPasswordAsync(
        Guid userId,
        string password,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyCollection<string>>> GetUserRoleAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result> AddToRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken);

    Task<Result<string>> GenerateEmailConfirmationTokenAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result<string>> GeneratePasswordResetTokenAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result> ConfirmEmailAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken);

    Task<Result> ResetPasswordAsync(
        Guid userId,
        string token,
        string newPassword,
        CancellationToken cancellationToken);

    Task<Result> QueueEmailConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Result> QueuePasswordResetAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
