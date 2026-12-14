using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Application.ResetPassword;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Identity.Endpoints;

internal static class ResetPasswordEndpoint
{
    internal static RouteGroupBuilder MapResetPasswordEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/reset-password", ResetPasswordAsync)
            .AllowAnonymous()
            .RequireRateLimiting(IdentityModule.EmailRateLimitPolicy)
            .AddEndpointFilter(resultFilter)
            .WithName("ResetPassword");

        return group;
    }

    private static async Task<Result> ResetPasswordAsync(
        [FromBody] ResetPasswordRequest request,
        ICommandHandler<ResetPasswordCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new ResetPasswordCommand(
            request.Email,
            request.Token,
            request.NewPassword);

        return await handler.Handle(command, cancellationToken);
    }
}

internal sealed record ResetPasswordRequest(
    string Email,
    string Token,
    string NewPassword);
