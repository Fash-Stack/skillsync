using System.Net;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.Common;
using SkillSync.Payments.Application.GetMyInstalments;
using SkillSync.Payments.Application.PayInstalment;
using SkillSync.Payments.Application.RecordPayment;
using SkillSync.Payments.Application.StartInstalmentPlan;
using SkillSync.Payments.Endpoints;
using SkillSync.Payments.Infrastructure.Outbox;
using SkillSync.Payments.Infrastructure.Overdue;
using SkillSync.Payments.Infrastructure.Paystack;
using SkillSync.Payments.Infrastructure.Persistence;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Payments;

public static class PaymentsModule
{
    internal const string StartPlanRateLimitPolicy = "payments-start-plan";
    internal const string PayInstalmentRateLimitPolicy = "payments-pay-instalment";
    internal const string WebhookRateLimitPolicy = "payments-webhook";

    public static IServiceCollection AddPaymentsModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string 'DefaultConnection' is missing.");

        services.Configure<PaymentsOptions>(
            configuration.GetSection(PaymentsOptions.SectionName));

        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        services.AddScoped<IInstalmentPlanRepository, InstalmentPlanRepository>();
        services.AddScoped<IPaymentNeedsReviewRepository, PaymentNeedsReviewRepository>();
        services.AddScoped<IInstalmentReadQueries, InstalmentReadQueries>();
        services.AddScoped<
            ICommandHandler<StartInstalmentPlanCommand, StartInstalmentPlanResponse>,
            StartInstalmentPlanHandler>();
        services.AddScoped<
            ICommandValidator<StartInstalmentPlanCommand>,
            StartInstalmentPlanValidator>();
        services.AddScoped<
            ICommandHandler<PayInstalmentCommand, PayInstalmentResponse>,
            PayInstalmentHandler>();
        services.AddScoped<
            ICommandValidator<PayInstalmentCommand>,
            PayInstalmentValidator>();
        services.AddScoped<
            IQueryHandler<GetMyInstalmentsQuery, MyInstalmentsResponse>,
            GetMyInstalmentsHandler>();
        services.AddScoped<ICommandHandler<RecordPaymentCommand>, RecordPaymentHandler>();
        services.AddScoped<ICommandValidator<RecordPaymentCommand>, RecordPaymentValidator>();

        services.AddDbContext<PaymentsDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        services.TryAddSingleton(TimeProvider.System);

        services.AddAuthorization(options =>
        {
            options.AddPolicy(Policies.RequireStudentRole, policy =>
                policy.RequireRole(Roles.Student));
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(
                StartPlanRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 5));

            options.AddPolicy(
                PayInstalmentRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 10));

            options.AddPolicy(
                WebhookRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 300));
        });

        AddPaymentGateway(services, configuration, environment);
        AddOverdueJob(services, configuration);

        return services;
    }

    private static void AddOverdueJob(
        IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(OverdueJobOptions.SectionName);
        var options = section.Get<OverdueJobOptions>() ?? new OverdueJobOptions();

        if (options.Enabled && options.IntervalMinutes <= 0)
        {
            throw new InvalidOperationException(
                "Payments:OverdueJob:IntervalMinutes must be greater than zero.");
        }

        services.Configure<OverdueJobOptions>(section);
        services.AddScoped<IOverdueInstalmentProcessor, OverdueInstalmentProcessor>();

        if (options.Enabled)
            services.AddHostedService<OverdueInstalmentBackgroundService>();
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

    public static IEndpointRouteBuilder MapPaymentsEndpoints(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(resultFilter);

        return PaymentsEndpoints.MapPaymentsEndpointsInternal(endpoints, resultFilter);
    }

    private static void AddPaymentGateway(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var provider = configuration["Payments:Provider"];

        if (string.IsNullOrWhiteSpace(provider))
        {
            if (environment.IsProduction())
            {
                throw new InvalidOperationException(
                    "Payments:Provider must be configured in production.");
            }

            provider = "Fake";
        }

        if (string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
        {
            if (environment.IsProduction())
            {
                throw new InvalidOperationException(
                    "The fake payment gateway cannot be used in production.");
            }

            services.Configure<PaystackOptions>(
                configuration.GetSection(PaystackOptions.SectionName));

            services.AddScoped<IPaymentGateway, FakePaymentGateway>();

            return;
        }

        if (string.Equals(provider, "Paystack", StringComparison.OrdinalIgnoreCase))
        {
            var section = configuration.GetSection(PaystackOptions.SectionName);
            var options = section.Get<PaystackOptions>() ?? new PaystackOptions();

            if (string.IsNullOrWhiteSpace(options.SecretKey))
            {
                throw new InvalidOperationException(
                    "Payments:Paystack:SecretKey is missing. Set it through " +
                    "environment variables or user-secrets when " +
                    "Payments:Provider is 'Paystack'.");
            }

            services.Configure<PaystackOptions>(section);

            services.AddHttpClient<IPaymentGateway, PaystackGateway>(client =>
            {
                client.BaseAddress = new Uri("https://api.paystack.co/");
                client.Timeout = TimeSpan.FromSeconds(15);
            });

            return;
        }

        throw new InvalidOperationException(
            $"Unsupported payments provider '{provider}'. Use 'Fake' or 'Paystack'.");
    }

    private static RateLimitPartition<string> CreateFixedWindowPartition(
        HttpContext httpContext,
        int permitLimit)
    {
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetClientIp(httpContext),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    }

    private static string GetClientIp(HttpContext httpContext)
    {
        var cloudflareAddress = httpContext.Request.Headers["CF-Connecting-IP"].ToString();

        if (IPAddress.TryParse(cloudflareAddress, out var address))
        {
            return address.ToString();
        }

        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
