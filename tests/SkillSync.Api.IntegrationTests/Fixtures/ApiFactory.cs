using System.Security.Cryptography;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Infrastructure.Persistence;
using SkillSync.Identity.Infrastructure.Persistence;

using Testcontainers.PostgreSql;

namespace SkillSync.Api.IntegrationTests.Fixtures;

public sealed class ApiFactory : IAsyncLifetime
{
    public const string AllowedOrigin = "https://web.example.com";

    private readonly PostgreSqlContainer _database =
        new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly Dictionary<string, string?> _previousEnvironment = [];

    private WebApplicationFactory<Program> _factory = null!;

    public HttpClient CreateClient() => _factory.CreateClient();

    public IServiceProvider Services => _factory.Services;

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

        SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            connectionString);
        SetEnvironmentVariable("Jwt__Issuer", "SkillSync.IntegrationTests");
        SetEnvironmentVariable("Jwt__Audience", "SkillSync.IntegrationTests");
        SetEnvironmentVariable(
            "Jwt__SecretKey",
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        SetEnvironmentVariable("Cors__AllowedOrigins__0", AllowedOrigin);

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.UseEnvironment("Testing"));
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();

        RestoreEnvironmentVariables();

        await _database.DisposeAsync();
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
