using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using SkillSync.Payments.Application;
using SkillSync.Payments.Application.GetMyInstalments;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Payments.Endpoints;

internal static class GetMyInstalmentsEndpoint
{
    internal static RouteGroupBuilder MapGetMyInstalmentsEndpoint(
        this RouteGroupBuilder group,
        IEndpointFilter resultFilter)
    {
        group.MapGet("/my-instalments", GetAsync)
            .RequireAuthorization(Policies.RequireStudentRole)
            .AddEndpointFilter(resultFilter)
            .WithName("GetMyInstalments");

        return group;
    }

    private static Task<Result<MyInstalmentsResponse>> GetAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetMyInstalmentsQuery, MyInstalmentsResponse> handler,
        CancellationToken cancellationToken)
    {
        var studentId = user.GetUserId();

        if (studentId is null)
        {
            return Task.FromResult(Result.Failure<MyInstalmentsResponse>(
                PaymentsApplicationErrors.MissingSubject));
        }

        return handler.Handle(
            new GetMyInstalmentsQuery(studentId.Value),
            cancellationToken);
    }
}
