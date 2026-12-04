using System.Net;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Application.Common;
using SkillSync.Identity.Application.Login;
using SkillSync.Identity.Application.Logout;
using SkillSync.Identity.Application.RefreshToken;
using SkillSync.Identity.Application.Register;
using SkillSync.Identity.Contracts;
using SkillSync.Identity.Endpoints;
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
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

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
        services.AddScoped<
            ICommandHandler<RegisterCommand, RegisterResponse>, RegisterHandler>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<ICommandHandler<LoginCommand, AuthTokensResponse>, LoginHandler>();
        services.AddScoped<ICommandHandler<RefreshTokenCommand, AuthTokensResponse>, RefreshTokenHandler>();
        services.AddScoped<ICommandHandler<LogoutCommand>, LogoutHandler>();
        services.AddScoped<ICommandValidator<RegisterCommand>, RegisterValidator>();
        services.AddScoped<ICommandValidator<LoginCommand>, LoginValidator>();
        services.AddScoped<ICommandValidator<RefreshTokenCommand>, RefreshTokenValidator>();
        services.AddScoped<IIdentityApi, IdentityApi>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        services.AddDbContext<IdentityDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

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
            .AddEntityFrameworkStores<IdentityDbContext>();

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
        });

        return services;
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
