using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using SkillSync.Api.IntegrationTests.Fixtures;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Api.IntegrationTests.Identity;

public class MeFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Password1!";

    [Fact]
    public async Task Me_without_token_returns_unauthorized()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_returns_only_the_callers_own_profile_without_email()
    {
        var first = await RegisterConfirmAndLoginAsync("First Student");
        var second = await RegisterConfirmAndLoginAsync("Second Student");

        var firstMe = await first.Client.GetFromJsonAsync<MeResponse>("/auth/me");
        var secondMe = await second.Client.GetFromJsonAsync<MeResponse>("/auth/me");

        Assert.NotNull(firstMe);
        Assert.NotNull(secondMe);
        Assert.Equal(first.UserId, firstMe!.Id);
        Assert.Equal("First Student", firstMe.DisplayName);
        Assert.Contains(Roles.Student, firstMe.Roles);
        Assert.Equal(second.UserId, secondMe!.Id);
        Assert.NotEqual(firstMe.Id, secondMe.Id);

        var raw = await first.Client.GetStringAsync("/auth/me");

        Assert.DoesNotContain("email", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@example.com", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("<b>Sam</b>")]
    public async Task Register_rejects_a_bad_display_name(string displayName)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/register",
            new
            {
                Email = $"bad-name-{Guid.NewGuid():N}@example.com",
                Password,
                DisplayName = displayName
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<(Guid UserId, HttpClient Client)> RegisterConfirmAndLoginAsync(
        string displayName)
    {
        var client = factory.CreateClient();
        var email = $"me-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password, displayName));

        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var registered = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(registered);

        await factory.ConfirmUserAsync(email);

        var login = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<TokensResponse>();
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);

        return (registered!.UserId, client);
    }

    private sealed record RegisterRequest(
        string Email,
        string Password,
        string DisplayName);

    private sealed record RegisterResponse(Guid UserId);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record TokensResponse(string AccessToken, string RefreshToken);

    private sealed record MeResponse(
        Guid Id,
        string DisplayName,
        IReadOnlyCollection<string> Roles);
}
