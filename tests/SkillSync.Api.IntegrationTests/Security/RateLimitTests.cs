using System.Net;
using System.Net.Http.Json;

using SkillSync.Api.IntegrationTests.Fixtures;

namespace SkillSync.Api.IntegrationTests.Security;

public class RateLimitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const int AttemptsPerWindow = 10;

    [Fact]
    public async Task Login_returns_429_after_too_many_attempts()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.10");

        for (var attempt = 0; attempt < AttemptsPerWindow; attempt++)
        {
            var response = await LoginAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var rejected = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Fact]
    public async Task Refresh_returns_429_after_too_many_attempts()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.20");

        for (var attempt = 0; attempt < AttemptsPerWindow; attempt++)
        {
            var response = await RefreshAsync(client);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var rejected = await RefreshAsync(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Fact]
    public async Task Different_cloudflare_addresses_do_not_share_a_limit()
    {
        var firstClient = factory.CreateClient();
        firstClient.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.30");

        for (var attempt = 0; attempt < AttemptsPerWindow; attempt++)
        {
            var response = await LoginAsync(firstClient);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var rejected = await LoginAsync(firstClient);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);

        var secondClient = factory.CreateClient();
        secondClient.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.31");

        var secondUser = await LoginAsync(secondClient);

        Assert.Equal(HttpStatusCode.Unauthorized, secondUser.StatusCode);
    }

    [Fact]
    public async Task Different_forwarded_for_addresses_do_not_share_a_limit()
    {
        var firstClient = factory.CreateClient();
        firstClient.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.10");

        for (var attempt = 0; attempt < AttemptsPerWindow; attempt++)
        {
            var response = await LoginAsync(firstClient);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var rejected = await LoginAsync(firstClient);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);

        var secondClient = factory.CreateClient();
        secondClient.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.11");

        var secondUser = await LoginAsync(secondClient);

        Assert.Equal(HttpStatusCode.Unauthorized, secondUser.StatusCode);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client)
    {
        return client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("student@example.com", "Password1!"));
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client)
    {
        return client.PostAsJsonAsync(
            "/auth/refresh",
            new RefreshRequest("not-a-real-refresh-token"));
    }

    private sealed record LoginRequest(string Email, string Password);

    private sealed record RefreshRequest(string RefreshToken);
}
