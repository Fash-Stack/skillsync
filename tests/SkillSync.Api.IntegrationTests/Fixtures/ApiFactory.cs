using System.Security.Cryptography;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using SkillSync.Identity.Infrastructure.Persistence;

using Testcontainers.PostgreSql;

namespace SkillSync.Api.IntegrationTests.Fixtures;

public sealed class ApiFactory : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database =
        new PostgreSqlBuilder("postgres:17-alpine").Build();

    private WebApplicationFactory<Program> _factory = null!;

    public HttpClient CreateClient() => _factory.CreateClient();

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

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration(configuration =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = connectionString,
                        ["Jwt:Issuer"] = "SkillSync.IntegrationTests",
                        ["Jwt:Audience"] = "SkillSync.IntegrationTests",
                        ["Jwt:SecretKey"] = Convert.ToBase64String(
                            RandomNumberGenerator.GetBytes(32))
                    });
                });
            });
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();

        await _database.DisposeAsync();
    }
}
