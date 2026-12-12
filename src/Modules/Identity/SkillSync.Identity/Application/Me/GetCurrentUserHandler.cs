using SkillSync.Identity.Application.Abstractions;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Application.Me;

internal sealed class GetCurrentUserHandler(
    IIdentityUserService identityUserService)
    : IQueryHandler<GetCurrentUserQuery, CurrentUserResponse>
{
    public async Task<Result<CurrentUserResponse>> Handle(
        GetCurrentUserQuery query,
        CancellationToken cancellationToken)
    {
        var profileResult = await identityUserService.GetProfileAsync(
            query.UserId,
            cancellationToken);

        if (profileResult.IsFailure)
            return Result.Failure<CurrentUserResponse>(profileResult.Error);

        var profile = profileResult.Value;

        return Result.Success(new CurrentUserResponse(
            profile.Id,
            profile.DisplayName,
            profile.Roles));
    }
}
