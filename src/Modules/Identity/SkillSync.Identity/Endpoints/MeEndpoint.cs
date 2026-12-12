using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Application.Me;
using SkillSync.Identity.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Endpoints;

internal static class MeEndpoint
{
    internal static RouteGroupBuilder MapMeEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/me", GetAsync)
            .RequireAuthorization()
            .AddEndpointFilter(resultFilter)
            .WithName("GetCurrentUser");

        return group;
    }

    private static Task<Result<CurrentUserResponse>> GetAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetCurrentUserQuery, CurrentUserResponse> handler,
        CancellationToken cancellationToken)
    {
        var subject = user.FindFirstValue("sub");

        if (!Guid.TryParse(subject, out var userId))
        {
            return Task.FromResult(
                Result.Failure<CurrentUserResponse>(IdentityErrors.MissingSubject));
        }

        return handler.Handle(
            new GetCurrentUserQuery(userId),
            cancellationToken);
    }
}
