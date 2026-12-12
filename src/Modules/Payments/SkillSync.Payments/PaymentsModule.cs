using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Infrastructure.Persistence;

namespace SkillSync.Payments;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string 'DefaultConnection' is missing.");

        services.AddScoped<IInstalmentPlanRepository, InstalmentPlanRepository>();
        services.AddScoped<IInstalmentReadQueries, InstalmentReadQueries>();

        services.AddDbContext<PaymentsDbContext>(options =>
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
            .GetRequiredService<PaymentsDbContext>();

        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
