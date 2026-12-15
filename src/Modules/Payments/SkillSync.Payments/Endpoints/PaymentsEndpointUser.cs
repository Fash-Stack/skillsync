using System.Security.Claims;

using SkillSync.Identity.Contracts;
using SkillSync.Payments.Application;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Endpoints;

internal static class PaymentsEndpointUser
{
    internal static async Task<Result<UserSummary>> ResolveAsync(
        ClaimsPrincipal principal,
        IIdentityApi identityApi,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(identityApi);

        var userId = principal.GetUserId();

        if (userId is null)
        {
            return Result.Failure<UserSummary>(
                PaymentsApplicationErrors.MissingSubject);
        }

        var user = await identityApi.GetUserByIdAsync(
            userId.Value,
            cancellationToken);

        if (user is null)
        {
            return Result.Failure<UserSummary>(
                PaymentsApplicationErrors.UserNotFound);
        }

        return Result.Success(user);
    }
}
