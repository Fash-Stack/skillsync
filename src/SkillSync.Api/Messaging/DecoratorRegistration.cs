using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Api.Messaging;

internal static class DecoratorRegistration
{
    public static IServiceCollection AddCommandDecorators(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Decorate(
            services,
            typeof(ICommandHandler<>),
            typeof(ValidationCommandHandler<>),
            typeof(LoggingCommandHandler<>));

        Decorate(
            services,
            typeof(ICommandHandler<,>),
            typeof(ValidationCommandHandler<,>),
            typeof(LoggingCommandHandler<,>));

        return services;
    }

    private static void Decorate(
        IServiceCollection services,
        Type handlerOpenType,
        Type validationOpenType,
        Type loggingOpenType)
    {
        for (var index = 0; index < services.Count; index++)
        {
            var descriptor = services[index];

            if (descriptor.ImplementationType is null)
                continue;

            if (!descriptor.ServiceType.IsGenericType ||
                descriptor.ServiceType.GetGenericTypeDefinition() != handlerOpenType)
                continue;

            services[index] = new ServiceDescriptor(
                descriptor.ServiceType,
                provider => CreateDecorated(
                    provider,
                    descriptor,
                    validationOpenType,
                    loggingOpenType),
                descriptor.Lifetime);
        }
    }

    private static object CreateDecorated(
        IServiceProvider provider,
        ServiceDescriptor descriptor,
        Type validationOpenType,
        Type loggingOpenType)
    {
        var arguments = descriptor.ServiceType.GetGenericArguments();

        var handler = ActivatorUtilities.CreateInstance(
            provider,
            descriptor.ImplementationType!);

        var validated = ActivatorUtilities.CreateInstance(
            provider,
            validationOpenType.MakeGenericType(arguments),
            handler);

        return ActivatorUtilities.CreateInstance(
            provider,
            loggingOpenType.MakeGenericType(arguments),
            validated);
    }
}
