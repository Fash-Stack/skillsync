using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Application.ConfirmEmail;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Endpoints;

internal static class ConfirmEmailEndpoint
{
    internal static RouteGroupBuilder MapConfirmEmailEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/confirm-email", ConfirmEmailAsync)
            .AllowAnonymous()
            .RequireRateLimiting(IdentityModule.EmailRateLimitPolicy)
            .AddEndpointFilter(resultFilter)
            .WithName("ConfirmEmail");

        return group;
    }

    private static async Task<Result> ConfirmEmailAsync(
        [FromBody] ConfirmEmailRequest request,
        ICommandHandler<ConfirmEmailCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ConfirmEmailCommand(request.UserId, request.Token);

        return await handler.Handle(command, cancellationToken);
    }
}

internal sealed record ConfirmEmailRequest(Guid UserId, string Token);
