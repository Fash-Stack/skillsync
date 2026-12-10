using System.Net;

using SkillSync.Api.IntegrationTests.Fixtures;

namespace SkillSync.Api.IntegrationTests.Security;

public class CorsPreflightTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Preflight_from_allowed_origin_gets_cors_headers()
    {
        using var request = CreatePreflightRequest(ApiFactory.AllowedOrigin);

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(
            ApiFactory.AllowedOrigin,
            response.Headers.GetValues("Access-Control-Allow-Origin").Single());

        var allowedHeaders = response.Headers
            .GetValues("Access-Control-Allow-Headers")
            .ToArray();

        Assert.Contains(allowedHeaders, value =>
            value.Contains("Authorization", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(allowedHeaders, value =>
            value.Contains("Content-Type", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Preflight_from_other_origin_gets_no_cors_headers()
    {
        using var request = CreatePreflightRequest("https://other.example.com");

        var response = await factory.CreateClient().SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage CreatePreflightRequest(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        return request;
    }
}
