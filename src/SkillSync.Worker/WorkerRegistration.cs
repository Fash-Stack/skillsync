using SkillSync.Api.Messaging;
using SkillSync.Worker.Outbox;

namespace SkillSync.Worker;

public static class WorkerRegistration
{
    public static IServiceCollection AddSkillSyncWorker(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddIntegrationEventMessaging();

        if (configuration.GetValue("Outbox:RunInBackground", defaultValue: true))
            services.AddHostedService<OutboxBackgroundService>();

        return services;
    }
}
