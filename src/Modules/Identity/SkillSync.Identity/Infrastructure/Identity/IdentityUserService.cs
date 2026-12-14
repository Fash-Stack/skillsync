using System.Text.Json;

using Microsoft.AspNetCore.Identity;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Contracts.Events;
using SkillSync.Identity.Domain;
using SkillSync.Identity.Infrastructure.Outbox;
using SkillSync.Identity.Infrastructure.Persistence;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Infrastructure.Identity;

internal sealed class IdentityUserService(
    UserManager<ApplicationUser> userManager,
    IdentityDbContext dbContext)
    : IIdentityUserService
{
    public async Task<Result<Guid>> CreateUserAsync(
        string email,
        string password,
        string displayName,
        string role,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!DisplayNamePolicy.IsValid(displayName))
            return Result.Failure<Guid>(IdentityErrors.InvalidDisplayName);

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = DisplayNamePolicy.Normalize(displayName),
            LockoutEnabled = true
        };

        var createResult = await userManager.CreateAsync(user, password);

        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            if (createResult.Errors.Any(error =>
            error.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return Result.Failure<Guid>(IdentityErrors.DuplicateEmail);
            }

            return Result.Failure<Guid>(IdentityErrors.UserCreationFailed);
        }

        var roleResult = await userManager.AddToRoleAsync(user, role);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            return Result.Failure<Guid>(IdentityErrors.RoleAssignmentFailed);
        }

        AddOutboxMessage(new UserRegisteredIntegrationEvent(user.Id));

        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Result.Success(user.Id);
    }

    public async Task<Result<UserProfile>> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return Result.Failure<UserProfile>(IdentityErrors.UserNotFound);

        var roles = await userManager.GetRolesAsync(user);

        return Result.Success(new UserProfile(
            user.Id,
            user.DisplayName,
            roles.ToArray()));
    }

    public async Task<Result<Guid>> FindUserByEmailAsync(
        string email,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
            return Result.Failure<Guid>(IdentityErrors.UserNotFound);

        return Result.Success(user.Id);
    }

    public async Task<Result<UserEmailState>> GetEmailStateAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return Result.Failure<UserEmailState>(IdentityErrors.UserNotFound);

        return Result.Success(ToEmailState(user));
    }

    public async Task<Result<UserEmailState>> FindEmailStateByEmailAsync(
        string email,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
            return Result.Failure<UserEmailState>(IdentityErrors.UserNotFound);

        return Result.Success(ToEmailState(user));
    }

    public async Task<Result<bool>> CheckPasswordAsync(
        Guid userId,
        string password,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return Result.Failure<bool>(IdentityErrors.UserNotFound);

        if (await userManager.IsLockedOutAsync(user))
            return Result.Failure<bool>(IdentityErrors.AccountLocked);

        var isPasswordValid = await userManager.CheckPasswordAsync(user, password);

        if (!isPasswordValid)
        {
            await userManager.AccessFailedAsync(user);

            if (await userManager.IsLockedOutAsync(user))
                return Result.Failure<bool>(IdentityErrors.AccountLocked);

            return Result.Success(false);
        }

        await userManager.ResetAccessFailedCountAsync(user);

        return Result.Success(true);
    }

    public async Task<Result<IReadOnlyCollection<string>>> GetUserRoleAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return Result.Failure<IReadOnlyCollection<string>>(IdentityErrors.UserNotFound);

        var roles = await userManager.GetRolesAsync(user);

        return Result.Success<IReadOnlyCollection<string>>(roles.ToArray());
    }

    public async Task<Result> AddToRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return Result.Failure(IdentityErrors.UserNotFound);

        var result = await userManager.AddToRoleAsync(user, role);

        if (!result.Succeeded)
            return Result.Failure(IdentityErrors.RoleAssignmentFailed);

        return Result.Success();
    }

    public async Task<Result<string>> GenerateEmailConfirmationTokenAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var userResult = await FindUserAsync(userId, cancellationToken);

        if (userResult.IsFailure)
            return Result.Failure<string>(userResult.Error);

        var token = await userManager.GenerateEmailConfirmationTokenAsync(userResult.Value);

        return Result.Success(token);
    }

    public async Task<Result<string>> GeneratePasswordResetTokenAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var userResult = await FindUserAsync(userId, cancellationToken);

        if (userResult.IsFailure)
            return Result.Failure<string>(userResult.Error);

        var token = await userManager.GeneratePasswordResetTokenAsync(userResult.Value);

        return Result.Success(token);
    }

    public async Task<Result> ConfirmEmailAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
            return Result.Failure(IdentityErrors.InvalidEmailConfirmationLink);

        var userResult = await FindUserAsync(userId, cancellationToken);

        if (userResult.IsFailure)
            return Result.Failure(IdentityErrors.InvalidEmailConfirmationLink);

        var result = await userManager.ConfirmEmailAsync(userResult.Value, token);

        if (!result.Succeeded)
            return Result.Failure(IdentityErrors.InvalidEmailConfirmationLink);

        return Result.Success();
    }

    public async Task<Result> ResetPasswordAsync(
        Guid userId,
        string token,
        string newPassword,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
            return Result.Failure(IdentityErrors.InvalidPasswordResetLink);

        var userResult = await FindUserAsync(userId, cancellationToken);

        if (userResult.IsFailure)
            return Result.Failure(IdentityErrors.InvalidPasswordResetLink);

        var result = await userManager.ResetPasswordAsync(userResult.Value, token, newPassword);

        if (!result.Succeeded)
            return Result.Failure(IdentityErrors.InvalidPasswordResetLink);

        return Result.Success();
    }

    public async Task<Result> QueueEmailConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        AddOutboxMessage(new EmailConfirmationRequestedIntegrationEvent(userId));

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> QueuePasswordResetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        AddOutboxMessage(new PasswordResetRequestedIntegrationEvent(userId));

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private async Task<Result<ApplicationUser>> FindUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
            return Result.Failure<ApplicationUser>(IdentityErrors.UserNotFound);

        return Result.Success(user);
    }

    private static UserEmailState ToEmailState(ApplicationUser user)
    {
        return new UserEmailState(user.Id, user.Email ?? string.Empty, user.EmailConfirmed);
    }

    private void AddOutboxMessage<TIntegrationEvent>(TIntegrationEvent integrationEvent)
        where TIntegrationEvent : IIntegrationEvent
    {
        var outboxMessage = OutboxMessage.Create(
            typeof(TIntegrationEvent).FullName!,
            JsonSerializer.Serialize(integrationEvent),
            DateTimeOffset.UtcNow);

        dbContext.OutboxMessages.Add(outboxMessage);
    }
}
