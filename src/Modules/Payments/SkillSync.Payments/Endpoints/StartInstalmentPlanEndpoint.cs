using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using SkillSync.Identity.Contracts;
using SkillSync.Payments.Application.StartInstalmentPlan;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Payments.Endpoints;

internal static class StartInstalmentPlanEndpoint
{
    internal static RouteGroupBuilder MapStartInstalmentPlanEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapPost("/plans", StartAsync)
            .RequireAuthorization(Policies.RequireStudentRole)
            .RequireRateLimiting(PaymentsModule.StartPlanRateLimitPolicy)
            .AddEndpointFilter(resultFilter)
            .WithName("StartInstalmentPlan");

        return group;
    }

    private static async Task<Result<StartInstalmentPlanResponse>> StartAsync(
        [FromBody] StartInstalmentPlanRequest request,
        ClaimsPrincipal user,
        IIdentityApi identityApi,
        ICommandHandler<StartInstalmentPlanCommand, StartInstalmentPlanResponse> handler,
        CancellationToken cancellationToken)
    {
        var student = await PaymentsEndpointUser.ResolveAsync(
            user,
            identityApi,
            cancellationToken);

        if (student.IsFailure)
        {
            return Result.Failure<StartInstalmentPlanResponse>(student.Error);
        }

        return await handler.Handle(
            new StartInstalmentPlanCommand(
                student.Value.Id,
                student.Value.Email,
                request.CourseId,
                request.Parts,
                request.FirstDueDate),
            cancellationToken);
    }
}

internal sealed record StartInstalmentPlanRequest(
    Guid CourseId,
    int Parts,
    DateOnly FirstDueDate);
