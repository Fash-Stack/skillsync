using System.Net;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.ConfirmEmail;
using SkillSync.Identity.Application.ForgotPassword;
using SkillSync.Identity.Application.Login;
using SkillSync.Identity.Application.Logout;
using SkillSync.Identity.Application.Me;
using SkillSync.Identity.Application.RefreshToken;
using SkillSync.Identity.Application.Register;
using SkillSync.Identity.Application.ResendConfirmation;
using SkillSync.Identity.Application.ResetPassword;
using SkillSync.Identity.Contracts;
using SkillSync.Identity.Contracts.Events;
using SkillSync.Identity.Endpoints;
using SkillSync.Identity.Infrastructure.Email;
using SkillSync.Identity.Infrastructure.Identity;
using SkillSync.Identity.Infrastructure.Outbox;
using SkillSync.Identity.Infrastructure.Persistence;
using SkillSync.Identity.Infrastructure.PublicApi;
using SkillSync.Identity.Infrastructure.Tokens;
using SkillSync.SharedKernel.Messaging;


namespace SkillSync.Identity;

public static class IdentityModule
{
    internal const string RegistrationRateLimitPolicy = "registration";
    internal const string LoginRateLimitPolicy = "login";
    internal const string RefreshRateLimitPolicy = "refresh";
    internal const string EmailRateLimitPolicy = "email";
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var jwtOptions = new JwtOptions 
        { 
            Issuer = configuration["Jwt:Issuer"]
                ?? throw new InvalidOperationException("JWT issuer is missing."),
            Audience = configuration["Jwt:Audience"]
                ?? throw new InvalidOperationException("JWT audience is missing."),
            SecretKey = configuration["Jwt:SecretKey"]
                ?? throw new InvalidOperationException("JWT secret key is missing."),
        };

        jwtOptions.Validate();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string 'DefaultConnection' is missing.");

        services.AddSingleton(jwtOptions);
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<IIdentityUserService, IdentityUserService>();
        services.AddScoped<IdentityRoleSeeder>();
        services.AddScoped<IdentityUserSeeder>();
        services.AddScoped<
            ICommandHandler<RegisterCommand, RegisterResponse>, RegisterHandler>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<
            IQueryHandler<GetCurrentUserQuery, CurrentUserResponse>, GetCurrentUserHandler>();
        services.AddScoped<ICommandHandler<LoginCommand, AuthTokensResponse>, LoginHandler>();
        services.AddScoped<ICommandHandler<RefreshTokenCommand, AuthTokensResponse>, RefreshTokenHandler>();
        services.AddScoped<ICommandHandler<LogoutCommand>, LogoutHandler>();
        services.AddScoped<ICommandHandler<ConfirmEmailCommand>, ConfirmEmailHandler>();
        services.AddScoped<ICommandHandler<ResendConfirmationCommand>, ResendConfirmationHandler>();
        services.AddScoped<ICommandHandler<ForgotPasswordCommand>, ForgotPasswordHandler>();
        services.AddScoped<ICommandHandler<ResetPasswordCommand>, ResetPasswordHandler>();
        services.AddScoped<ICommandValidator<RegisterCommand>, RegisterValidator>();
        services.AddScoped<ICommandValidator<LoginCommand>, LoginValidator>();
        services.AddScoped<ICommandValidator<RefreshTokenCommand>, RefreshTokenValidator>();
        services.AddScoped<ICommandValidator<ConfirmEmailCommand>, ConfirmEmailValidator>();
        services.AddScoped<ICommandValidator<ResendConfirmationCommand>, ResendConfirmationValidator>();
        services.AddScoped<ICommandValidator<ForgotPasswordCommand>, ForgotPasswordValidator>();
        services.AddScoped<ICommandValidator<ResetPasswordCommand>, ResetPasswordValidator>();
        services.AddScoped<IIdentityApi, IdentityApi>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();
        services.AddScoped<
            IIntegrationEventConsumer<UserRegisteredIntegrationEvent>,
            UserRegisteredEmailConsumer>();
        services.AddScoped<
            IIntegrationEventConsumer<EmailConfirmationRequestedIntegrationEvent>,
            EmailConfirmationRequestedEmailConsumer>();
        services.AddScoped<
            IIntegrationEventConsumer<PasswordResetRequestedIntegrationEvent>,
            PasswordResetRequestedEmailConsumer>();

        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.AddSingleton<FakeEmailStore>();
        services.AddSingleton<IEmailLinkBuilder, EmailLinkBuilder>();
        services.AddSingleton<IEmailTokenEncoder, EmailTokenEncoder>();
        AddEmailSender(services, configuration, environment);

        services.AddDbContext<IdentityDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddDataProtection()
            .SetApplicationName("SkillSync")
            .PersistKeysToDbContext<IdentityDbContext>();

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromHours(3));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(
                RegistrationRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 5));

            options.AddPolicy(
                LoginRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 10));

            options.AddPolicy(
                RefreshRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 10));

            options.AddPolicy(
                EmailRateLimitPolicy,
                httpContext => CreateFixedWindowPartition(httpContext, permitLimit: 20));
        });

        return services;
    }

    private static void AddEmailSender(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(configuration["Email:WebAppBaseUrl"]))
        {
            throw new InvalidOperationException(
                "Email:WebAppBaseUrl is missing.");
        }

        var provider = configuration["Email:Provider"];

        if (string.IsNullOrWhiteSpace(provider))
        {
            if (environment.IsProduction())
            {
                throw new InvalidOperationException(
                    "Email:Provider must be configured in production.");
            }

            provider = "Fake";
        }

        if (string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
        {
            if (environment.IsProduction())
            {
                throw new InvalidOperationException(
                    "The fake email sender cannot be used in production.");
            }

            services.AddScoped<IEmailSender, FakeEmailSender>();

            return;
        }

        if (string.Equals(provider, "Resend", StringComparison.OrdinalIgnoreCase))
        {
            var apiKey = configuration["Email:Resend:ApiKey"];
            var from = configuration["Email:Resend:From"];

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException(
                    "Email:Resend:ApiKey is missing.");
            }

            if (string.IsNullOrWhiteSpace(from))
            {
                throw new InvalidOperationException(
                    "Email:Resend:From is missing.");
            }

            services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
            {
                client.BaseAddress = new Uri("https://api.resend.com/");
                client.Timeout = TimeSpan.FromSeconds(30);
            });

            return;
        }

        throw new InvalidOperationException(
            $"Unsupported email provider '{provider}'. Use 'Fake' or 'Resend'.");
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

    public static async Task InitializeAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        await using var scope = serviceProvider.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<IdentityDbContext>();

        await dbContext.Database.MigrateAsync(cancellationToken);

        var roleSeeder = scope.ServiceProvider
            .GetRequiredService<IdentityRoleSeeder>();

        await roleSeeder.SeedAsync(cancellationToken);

        var userSeeder = scope.ServiceProvider
            .GetRequiredService<IdentityUserSeeder>();

        await userSeeder.SeedAsync(cancellationToken);
    }

    public static IEndpointRouteBuilder MapIdentityEndpoints(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(resultFilter);

        return IdentityEndpoints.MapIdentityEndpointsInternal(endpoints, resultFilter);
    }
}
