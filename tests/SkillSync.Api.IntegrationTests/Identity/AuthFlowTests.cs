using System.Net;
using System.Net.Http.Json;

using SkillSync.Api.IntegrationTests.Fixtures;

namespace SkillSync.Api.IntegrationTests.Identity;

public class AuthFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Password1!";

    [Fact]
    public async Task Register_then_login_then_refresh_rotates_and_detects_reuse()
    {
        var client = factory.CreateClient();
        var email = $"student-{Guid.NewGuid():N}@example.com";

        var registerResponse = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password));

        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var registered = await registerResponse.Content
            .ReadFromJsonAsync<RegisterResponse>();

        Assert.NotNull(registered);
        Assert.NotEqual(Guid.Empty, registered!.UserId);

        await factory.ConfirmUserAsync(email);

        var login = await LoginAsync(client, email);

        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(login.RefreshToken));

        var refreshResponse = await client.PostAsJsonAsync(
            "/auth/refresh",
            new RefreshRequest(login.RefreshToken));

        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        var refreshed = await refreshResponse.Content
            .ReadFromJsonAsync<TokensResponse>();

        Assert.NotNull(refreshed);
        Assert.NotEqual(login.RefreshToken, refreshed!.RefreshToken);

        var reuseResponse = await client.PostAsJsonAsync(
            "/auth/refresh",
            new RefreshRequest(login.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);

        var revokedResponse = await client.PostAsJsonAsync(
            "/auth/refresh",
            new RefreshRequest(refreshed.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, revokedResponse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var client = factory.CreateClient();
        var email = $"student-{Guid.NewGuid():N}@example.com";

        var registerResponse = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password));

        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        await factory.ConfirmUserAsync(email);

        var login = await LoginAsync(client, email);

        var logoutResponse = await client.PostAsJsonAsync(
            "/auth/logout",
            new RefreshRequest(login.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var refreshResponse = await client.PostAsJsonAsync(
            "/auth/refresh",
            new RefreshRequest(login.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    private static async Task<TokensResponse> LoginAsync(
        HttpClient client,
        string email)
    {
        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<TokensResponse>();

        Assert.NotNull(tokens);

        return tokens!;
    }

    private sealed record RegisterRequest(string Email, string Password);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record RefreshRequest(string RefreshToken);

    private sealed record RegisterResponse(Guid UserId);

    private sealed record TokensResponse(string AccessToken, string RefreshToken);
}
