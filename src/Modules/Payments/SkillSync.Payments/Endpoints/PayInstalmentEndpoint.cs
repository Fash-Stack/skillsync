using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Contracts;
using SkillSync.Payments.Application.PayInstalment;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Payments.Endpoints;

internal static class PayInstalmentEndpoint
{
    internal static RouteGroupBuilder MapPayInstalmentEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/plans/{planId:guid}/instalments/{number:int}/pay", PayAsync)
            .RequireAuthorization(Policies.RequireStudentRole)
            .RequireRateLimiting(PaymentsModule.PayInstalmentRateLimitPolicy)
            .AddEndpointFilter(resultFilter)
            .WithName("PayInstalment");

        return group;
    }

    private static async Task<Result<PayInstalmentResponse>> PayAsync(
        Guid planId,
        int number,
        ClaimsPrincipal user,
        IIdentityApi identityApi,
        ICommandHandler<PayInstalmentCommand, PayInstalmentResponse> handler,
        CancellationToken cancellationToken)
    {
        var student = await PaymentsEndpointUser.ResolveAsync(
            user,
            identityApi,
            cancellationToken);

        if (student.IsFailure)
        {
            return Result.Failure<PayInstalmentResponse>(student.Error);
        }

        return await handler.Handle(
            new PayInstalmentCommand(
                student.Value.Id,
                student.Value.Email,
                planId,
                number),
            cancellationToken);
    }
}
