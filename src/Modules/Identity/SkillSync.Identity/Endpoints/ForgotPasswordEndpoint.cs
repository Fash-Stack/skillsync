using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Application.ForgotPassword;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Endpoints;

internal static class ForgotPasswordEndpoint
{
    internal static RouteGroupBuilder MapForgotPasswordEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/forgot-password", ForgotPasswordAsync)
            .AllowAnonymous()
            .RequireRateLimiting(IdentityModule.EmailRateLimitPolicy)
            .AddEndpointFilter(resultFilter)
            .WithName("ForgotPassword");

        return group;
    }

    private static async Task<Result> ForgotPasswordAsync(
        [FromBody] ForgotPasswordRequest request,
        ICommandHandler<ForgotPasswordCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ForgotPasswordCommand(request.Email);

        return await handler.Handle(command, cancellationToken);
    }
}

internal sealed record ForgotPasswordRequest(string Email);
