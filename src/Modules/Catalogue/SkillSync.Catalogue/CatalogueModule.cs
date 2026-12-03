using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Catalogue.Infrastructure.Outbox;
using SkillSync.Catalogue.Infrastructure.Persistence;

using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue;

public static class CatalogueModule
{
    public static IServiceCollection AddCatalogueModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string 'DefaultConnection' is missing.");

        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        services.AddDbContext<CatalogueDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        return services;
    }

    public static async Task InitializeAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        await using var scope = serviceProvider.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<CatalogueDbContext>();

        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
