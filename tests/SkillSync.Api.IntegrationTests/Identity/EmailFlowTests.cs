using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

using SkillSync.Api.IntegrationTests.Fixtures;

namespace SkillSync.Api.IntegrationTests.Identity;

public class EmailFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Password1!";
    private const string NewPassword = "NewPassword2!";

    [Fact]
    public async Task Confirmation_token_survives_app_restart()
    {
        var client = factory.CreateClient();
        var email = UniqueEmail("restart");

        var registered = await RegisterAsync(client, email);

        await factory.ProcessOutboxAsync();

        var message = SingleEmailTo(email, "Confirm your SkillSync email");
        var link = ExtractLink(message.Body);
        var (userId, token) = ParseConfirmLink(link);

        Assert.Equal(registered.UserId, userId);

        await factory.RestartAsync();

        var restartedClient = factory.CreateClient();

        var confirm = await restartedClient.PostAsJsonAsync(
            "/auth/confirm-email",
            new ConfirmEmailRequest(userId, token));

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        var login = await restartedClient.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Login_requires_confirmed_email()
    {
        var client = factory.CreateClient();
        var email = UniqueEmail("unconfirmed");

        await RegisterAsync(client, email);

        var wrongPassword = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, "Wrong1!"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(
            "Identity.InvalidCredentials",
            (await ReadProblemAsync(wrongPassword)).Title);

        var correctPassword = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.Unauthorized, correctPassword.StatusCode);
        Assert.Equal(
            "Identity.EmailNotConfirmed",
            (await ReadProblemAsync(correctPassword)).Title);
    }

    [Fact]
    public async Task Confirmation_with_invalid_token_returns_general_error()
    {
        var client = factory.CreateClient();

        await RegisterAsync(client, UniqueEmail("bad-token"));

        var response = await client.PostAsJsonAsync(
            "/auth/confirm-email",
            new ConfirmEmailRequest(Guid.NewGuid(), "not-a-real-token"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Identity.InvalidEmailConfirmationLink",
            (await ReadProblemAsync(response)).Title);
    }

    [Fact]
    public async Task Resend_confirmation_always_returns_no_content()
    {
        var client = factory.CreateClient();
        var unknownEmail = UniqueEmail("unknown-resend");

        var unknownResponse = await client.PostAsJsonAsync(
            "/auth/resend-confirmation",
            new ResendConfirmationRequest(unknownEmail));

        Assert.Equal(HttpStatusCode.NoContent, unknownResponse.StatusCode);

        await factory.ProcessOutboxAsync();

        Assert.DoesNotContain(
            factory.Emails.Messages,
            message => message.To == unknownEmail);

        var email = UniqueEmail("resend");

        await RegisterAsync(client, email);
        await factory.ProcessOutboxAsync();

        Assert.Equal(1, CountEmailsTo(email));

        var resend = await client.PostAsJsonAsync(
            "/auth/resend-confirmation",
            new ResendConfirmationRequest(email));

        Assert.Equal(HttpStatusCode.NoContent, resend.StatusCode);

        await factory.ProcessOutboxAsync();

        Assert.Equal(2, CountEmailsTo(email));

        await factory.ConfirmUserAsync(email);

        var confirmedResend = await client.PostAsJsonAsync(
            "/auth/resend-confirmation",
            new ResendConfirmationRequest(email));

        Assert.Equal(HttpStatusCode.NoContent, confirmedResend.StatusCode);

        await factory.ProcessOutboxAsync();

        Assert.Equal(2, CountEmailsTo(email));
    }

    [Fact]
    public async Task Forgot_password_sends_link_and_reset_revokes_refresh_tokens()
    {
        var client = factory.CreateClient();
        var email = UniqueEmail("reset");

        await RegisterAsync(client, email);
        await factory.ProcessOutboxAsync();
        await factory.ConfirmUserAsync(email);

        var login = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<TokensResponse>();
        Assert.NotNull(tokens);

        var unknownForgot = await client.PostAsJsonAsync(
            "/auth/forgot-password",
            new ForgotPasswordRequest(UniqueEmail("unknown-forgot")));

        Assert.Equal(HttpStatusCode.NoContent, unknownForgot.StatusCode);

        var forgot = await client.PostAsJsonAsync(
            "/auth/forgot-password",
            new ForgotPasswordRequest(email));

        Assert.Equal(HttpStatusCode.NoContent, forgot.StatusCode);

        await factory.ProcessOutboxAsync();

        var message = SingleEmailTo(email, "Reset your SkillSync password");
        var link = ExtractLink(message.Body);
        var (resetEmail, resetToken) = ParseResetLink(link);

        Assert.Equal(email, resetEmail);

        var reset = await client.PostAsJsonAsync(
            "/auth/reset-password",
            new ResetPasswordRequest(resetEmail, resetToken, NewPassword));

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        var refresh = await client.PostAsJsonAsync(
            "/auth/refresh",
            new RefreshRequest(tokens!.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var newLogin = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, NewPassword));

        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    private static async Task<RegisterResponse> RegisterAsync(
        HttpClient client,
        string email)
    {
        var response = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password, "Test Student"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var registered = await response.Content
            .ReadFromJsonAsync<RegisterResponse>();

        Assert.NotNull(registered);

        return registered!;
    }

    private int CountEmailsTo(string email)
    {
        return factory.Emails.Messages.Count(message => message.To == email);
    }

    private SkillSync.Identity.Application.Common.EmailMessage SingleEmailTo(
        string email,
        string subject)
    {
        return Assert.Single(
            factory.Emails.Messages,
            message => message.To == email && message.Subject == subject);
    }

    private static string UniqueEmail(string prefix)
    {
        return $"{prefix}-{Guid.NewGuid():N}@example.com";
    }

    private static string ExtractLink(string body)
    {
        var match = Regex.Match(body, "href=\"(?<url>[^\"]+)\"");

        Assert.True(match.Success);

        return match.Groups["url"].Value;
    }

    private static (Guid UserId, string Token) ParseConfirmLink(string link)
    {
        var query = ParseQuery(new Uri(link).Query);

        return (Guid.Parse(query["userId"]), query["token"]);
    }

    private static (string Email, string Token) ParseResetLink(string link)
    {
        var query = ParseQuery(new Uri(link).Query);

        return (query["email"], query["token"]);
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                part => part[0],
                part => Uri.UnescapeDataString(part[1]));
    }

    private static async Task<ProblemResponse> ReadProblemAsync(
        HttpResponseMessage response)
    {
        var problem = await response.Content
            .ReadFromJsonAsync<ProblemResponse>();

        Assert.NotNull(problem);

        return problem!;
    }

    private sealed record RegisterRequest(
        string Email,
        string Password,
        string DisplayName);

    private sealed record RegisterResponse(Guid UserId);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record TokensResponse(string AccessToken, string RefreshToken);

    private sealed record RefreshRequest(string RefreshToken);

    private sealed record ConfirmEmailRequest(Guid UserId, string Token);

    private sealed record ResendConfirmationRequest(string Email);

    private sealed record ForgotPasswordRequest(string Email);

    private sealed record ResetPasswordRequest(
        string Email,
        string Token,
        string NewPassword);

    private sealed record ProblemResponse(string? Title);
}
