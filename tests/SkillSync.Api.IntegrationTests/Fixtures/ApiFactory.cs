using System.Security.Cryptography;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Catalogue.Infrastructure.Persistence;
using SkillSync.Identity.Infrastructure.Email;
using SkillSync.Identity.Infrastructure.Identity;
using SkillSync.Identity.Infrastructure.Persistence;
using SkillSync.Payments.Contracts.Events;
using SkillSync.Payments.Infrastructure.Persistence;
using SkillSync.SharedKernel.Messaging;

using Testcontainers.PostgreSql;

namespace SkillSync.Api.IntegrationTests.Fixtures;

public sealed class ApiFactory : IAsyncLifetime
{
    public const string AllowedOrigin = "https://web.example.com";
    public const string WebAppBaseUrl = "http://localhost:3000";

    private readonly PostgreSqlContainer _database =
        new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly Dictionary<string, string?> _previousEnvironment = [];

    private WebApplicationFactory<Program> _factory = null!;

    public HttpClient CreateClient() => _factory.CreateClient();

    public IServiceProvider Services => _factory.Services;

    public string ConnectionString => _database.GetConnectionString();

    internal FakeEmailStore Emails => Services.GetRequiredService<FakeEmailStore>();

    internal RecordingPaymentSucceededListener PaymentListener =>
        Services.GetRequiredService<RecordingPaymentSucceededListener>();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        var connectionString = _database.GetConnectionString();

        await using (var dbContext = new IdentityDbContext(
            new DbContextOptionsBuilder<IdentityDbContext>()
                .UseNpgsql(connectionString)
                .Options))
        {
            await dbContext.Database.MigrateAsync();
        }

        await using (var dbContext = new CatalogueDbContext(
            new DbContextOptionsBuilder<CatalogueDbContext>()
                .UseNpgsql(connectionString)
                .Options))
        {
            await dbContext.Database.MigrateAsync();
        }

        await using (var dbContext = new PaymentsDbContext(
            new DbContextOptionsBuilder<PaymentsDbContext>()
                .UseNpgsql(connectionString)
                .Options))
        {
            await dbContext.Database.MigrateAsync();
        }

        SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            connectionString);
        SetEnvironmentVariable("Jwt__Issuer", "SkillSync.IntegrationTests");
        SetEnvironmentVariable("Jwt__Audience", "SkillSync.IntegrationTests");
        SetEnvironmentVariable(
            "Jwt__SecretKey",
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        SetEnvironmentVariable("Cors__AllowedOrigins__0", AllowedOrigin);
        SetEnvironmentVariable("Email__Provider", "Fake");
        SetEnvironmentVariable("Email__WebAppBaseUrl", WebAppBaseUrl);
        SetEnvironmentVariable("Outbox__RunInBackground", "false");
        SetEnvironmentVariable("Payments__OverdueJob__Enabled", "false");
        SetEnvironmentVariable("Payments__Provider", "Fake");
        SetEnvironmentVariable(
            "Payments__Paystack__WebhookSigningSecret",
            "whsec_test_integration_secret");
        SetEnvironmentVariable(
            "Payments__Paystack__SecretKey",
            "sk_test_integration_secret");

        _factory = CreateFactory();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();

        RestoreEnvironmentVariables();

        await _database.DisposeAsync();
    }

    public async Task RestartAsync()
    {
        await _factory.DisposeAsync();

        _factory = CreateFactory();
    }

    public async Task ProcessOutboxAsync()
    {
        using var scope = Services.CreateScope();

        var processors = scope.ServiceProvider.GetServices<IOutboxProcessor>();

        foreach (var processor in processors)
            await processor.ProcessAsync(CancellationToken.None);
    }

    public async Task ConfirmUserAsync(string email)
    {
        using var scope = Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByEmailAsync(email);

        Assert.NotNull(user);

        user!.EmailConfirmed = true;

        var result = await userManager.UpdateAsync(user);

        Assert.True(result.Succeeded);
    }

    private static WebApplicationFactory<Program> CreateFactory()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton<RecordingPaymentSucceededListener>();
                    services.AddScoped<IIntegrationEventConsumer<PaymentSucceededIntegrationEvent>>(
                        provider => provider.GetRequiredService<RecordingPaymentSucceededListener>());
                });
            });
    }

    private void SetEnvironmentVariable(string name, string value)
    {
        _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);

        Environment.SetEnvironmentVariable(name, value);
    }

    private void RestoreEnvironmentVariables()
    {
        foreach (var (name, value) in _previousEnvironment)
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}
