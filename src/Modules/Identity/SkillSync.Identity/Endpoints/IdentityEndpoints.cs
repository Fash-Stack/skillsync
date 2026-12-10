using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace SkillSync.Identity.Endpoints;

internal static class IdentityEndpoints
{
    internal static RouteGroupBuilder MapIdentityEndpointsInternal(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        var authGroup = endpoints.MapGroup("/auth")
            .WithTags("Authentication");

        authGroup.MapRegisterEndpoint(resultFilter);
        authGroup.MapLoginEndpoint(resultFilter);
        authGroup.MapMeEndpoint(resultFilter);
        authGroup.MapRefreshTokenEndpoint(resultFilter);
        authGroup.MapLogoutEndpoint(resultFilter);
        authGroup.MapConfirmEmailEndpoint(resultFilter);
        authGroup.MapResendConfirmationEndpoint(resultFilter);
        authGroup.MapForgotPasswordEndpoint(resultFilter);
        authGroup.MapResetPasswordEndpoint(resultFilter);

        return authGroup;
    }
}
