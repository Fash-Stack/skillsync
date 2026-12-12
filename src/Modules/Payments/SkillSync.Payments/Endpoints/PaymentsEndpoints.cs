using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace SkillSync.Payments.Endpoints;

internal static class PaymentsEndpoints
{
    internal static RouteGroupBuilder MapPaymentsEndpointsInternal(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        var paymentsGroup = endpoints.MapGroup("/payments")
            .WithTags("Payments");

        paymentsGroup.MapStartInstalmentPlanEndpoint(resultFilter);
        paymentsGroup.MapGetMyInstalmentsEndpoint(resultFilter);
        paymentsGroup.MapPayInstalmentEndpoint(resultFilter);

        endpoints.MapPaystackWebhookEndpoint();

        return paymentsGroup;
    }
}
