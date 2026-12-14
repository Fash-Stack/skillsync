using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Application.ResendConfirmation;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Endpoints;

internal static class ResendConfirmationEndpoint
{
    internal static RouteGroupBuilder MapResendConfirmationEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/resend-confirmation", ResendConfirmationAsync)
            .AllowAnonymous()
            .RequireRateLimiting(IdentityModule.EmailRateLimitPolicy)
            .AddEndpointFilter(resultFilter)
            .WithName("ResendConfirmation");

        return group;
    }

    private static async Task<Result> ResendConfirmationAsync(
        [FromBody] ResendConfirmationRequest request,
        ICommandHandler<ResendConfirmationCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ResendConfirmationCommand(request.Email);

        return await handler.Handle(command, cancellationToken);
    }
}

internal sealed record ResendConfirmationRequest(string Email);
