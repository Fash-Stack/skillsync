using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.RateLimiting;

using Microsoft.EntityFrameworkCore;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.ApproveCourse;
using SkillSync.Catalogue.Application.ArchiveCourse;
using SkillSync.Catalogue.Application.Browse.GetPublishedCourse;
using SkillSync.Catalogue.Application.Browse.ListCoursesInReview;
using SkillSync.Catalogue.Application.Browse.ListMyCourses;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;
using SkillSync.Catalogue.Application.CreateCourse;
using SkillSync.Catalogue.Application.DeleteCourse;
using SkillSync.Catalogue.Application.Lessons;
using SkillSync.Catalogue.Application.ReturnCourse;
using SkillSync.Catalogue.Application.RestoreCourse;
using SkillSync.Catalogue.Application.Sections;
using SkillSync.Catalogue.Application.SubmitCourse;
using SkillSync.Catalogue.Application.UpdateCourseDetails;
using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Contracts;
using SkillSync.Catalogue.Endpoints;
using SkillSync.Catalogue.Infrastructure.Outbox;
using SkillSync.Catalogue.Infrastructure.Persistence;
using SkillSync.Catalogue.Infrastructure.PublicApi;
using SkillSync.Catalogue.Infrastructure.Video;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Catalogue;

public static class CatalogueModule
{
    internal const string VideoWebhookRateLimitPolicy = "catalogue-video-webhook";

    public static IServiceCollection AddCatalogueModule(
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

        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<ICourseReadRepository, CourseReadRepository>();
        services.AddScoped<ICatalogueApi, CatalogueApi>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        AddVideo(services, configuration, environment);

        services.AddScoped<
            IQueryHandler<ListPublishedCoursesQuery, PagedResult<CourseListItemResponse>>,
            ListPublishedCoursesHandler>();
        services.AddScoped<
            IQueryHandler<GetPublishedCourseQuery, CourseDetailResponse>,
            GetPublishedCourseHandler>();
        services.AddScoped<
            IQueryHandler<ListMyCoursesQuery, PagedResult<MyCourseListItemResponse>>,
            ListMyCoursesHandler>();
        services.AddScoped<
            IQueryHandler<ListCoursesInReviewQuery, PagedResult<CourseListItemResponse>>,
            ListCoursesInReviewHandler>();

        services.AddScoped<
            ICommandHandler<CreateCourseCommand, CreateCourseResponse>, CreateCourseHandler>();
        services.AddScoped<
            ICommandHandler<UpdateCourseDetailsCommand>, UpdateCourseDetailsHandler>();
        services.AddScoped<ICommandValidator<CreateCourseCommand>, CreateCourseValidator>();
        services.AddScoped<
            ICommandValidator<UpdateCourseDetailsCommand>, UpdateCourseDetailsValidator>();

        services.AddScoped<
            ICommandHandler<AddSectionCommand, AddSectionResponse>, AddSectionHandler>();
        services.AddScoped<ICommandHandler<RemoveSectionCommand>, RemoveSectionHandler>();
        services.AddScoped<ICommandHandler<MoveSectionCommand>, MoveSectionHandler>();
        services.AddScoped<ICommandValidator<AddSectionCommand>, AddSectionValidator>();
        services.AddScoped<ICommandValidator<MoveSectionCommand>, MoveSectionValidator>();

        services.AddScoped<
            ICommandHandler<AddLessonCommand, AddLessonResponse>, AddLessonHandler>();
        services.AddScoped<ICommandHandler<RemoveLessonCommand>, RemoveLessonHandler>();
        services.AddScoped<ICommandHandler<MoveLessonCommand>, MoveLessonHandler>();
        services.AddScoped<ICommandValidator<AddLessonCommand>, AddLessonValidator>();
        services.AddScoped<ICommandValidator<MoveLessonCommand>, MoveLessonValidator>();

        services.AddScoped<ICommandHandler<SubmitCourseCommand>, SubmitCourseHandler>();
        services.AddScoped<ICommandHandler<ApproveCourseCommand>, ApproveCourseHandler>();
        services.AddScoped<ICommandHandler<ReturnCourseCommand>, ReturnCourseHandler>();
        services.AddScoped<ICommandValidator<ReturnCourseCommand>, ReturnCourseValidator>();
        services.AddScoped<ICommandHandler<ArchiveCourseCommand>, ArchiveCourseHandler>();
        services.AddScoped<ICommandHandler<RestoreCourseCommand>, RestoreCourseHandler>();
        services.AddScoped<ICommandHandler<DeleteCourseCommand>, DeleteCourseHandler>();

        services.AddScoped<
            ICommandHandler<RequestVideoUploadCommand, RequestVideoUploadResponse>,
            RequestVideoUploadHandler>();
        services.AddScoped<ICommandHandler<HandleVideoWebhookCommand>, HandleVideoWebhookHandler>();
        services.AddScoped<
            IQueryHandler<GetFreePreviewPlayLinkQuery, FreePreviewPlayLinkResponse>,
            GetFreePreviewPlayLinkHandler>();

        services.AddDbContext<CatalogueDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(Policies.RequireInstructorRole, policy =>
                policy.RequireRole(Roles.Instructor));

            options.AddPolicy(Policies.RequireAdminRole, policy =>
                policy.RequireRole(Roles.Admin));
        });

        return services;
    }

    private static void AddVideo(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var videoSection = configuration.GetSection(VideoOptions.SectionName);

        var options = videoSection.Get<VideoOptions>() ?? new VideoOptions();

        if (options.MaxUploadSizeBytes <= 0)
            throw new InvalidOperationException(
                "Video:MaxUploadSizeBytes must be greater than zero.");

        if (options.ProcessingTimeoutMinutes <= 0)
            throw new InvalidOperationException(
                "Video:ProcessingTimeoutMinutes must be greater than zero.");

        if (options.UseTestAssets && environment.IsProduction())
            throw new InvalidOperationException(
                "Video:UseTestAssets must not be enabled in production.");

        services.AddRateLimiter(rateLimiter =>
        {
            rateLimiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            rateLimiter.AddPolicy(
                VideoWebhookRateLimitPolicy,
                httpContext => RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 300,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
        });

        var allowedFileTypes = NormalizeAllowedFileTypes(
            videoSection.GetSection(nameof(VideoOptions.AllowedFileTypes)).Get<string[]>());

        services.TryAddSingleton(TimeProvider.System);

        services.Configure<VideoOptions>(videoSection);
        services.PostConfigure<VideoOptions>(
            video => video.AllowedFileTypes = allowedFileTypes);

        switch (options.Provider.Trim())
        {
            case "Fake":
                if (environment.IsProduction())
                    throw new InvalidOperationException(
                        "The fake video provider must not be used in production.");

                services.AddSingleton<IVideoService, FakeVideoService>();
                services.AddScoped<IVideoWebhookProcessor, FakeVideoWebhookProcessor>();
                services.AddScoped<IVideoReconciliationProcessor, VideoReconciliationProcessor>();
                services.AddHostedService<VideoReconciliationBackgroundService>();
                break;

            case "Mux":
                if (string.IsNullOrWhiteSpace(options.TokenId))
                    throw new InvalidOperationException("Video:TokenId is missing.");

                if (string.IsNullOrWhiteSpace(options.TokenSecret))
                    throw new InvalidOperationException("Video:TokenSecret is missing.");

                if (string.IsNullOrWhiteSpace(options.WebhookSigningSecret))
                    throw new InvalidOperationException("The video webhook signing secret is missing.");

                if (string.IsNullOrWhiteSpace(options.CorsOrigin))
                    throw new InvalidOperationException("Video:CorsOrigin is missing.");

                var basicToken = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes($"{options.TokenId.Trim()}:{options.TokenSecret.Trim()}"));

                services.AddHttpClient<IVideoService, MuxVideoService>(client =>
                {
                    client.BaseAddress = new Uri("https://api.mux.com/");
                    client.Timeout = TimeSpan.FromSeconds(15);
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue("Basic", basicToken);
                });

                services.AddScoped<IVideoWebhookProcessor, MuxWebhookProcessor>();
                services.AddScoped<IVideoReconciliationProcessor, VideoReconciliationProcessor>();
                services.AddHostedService<VideoReconciliationBackgroundService>();
                break;

            default:
                throw new InvalidOperationException(
                    $"Unknown video provider '{options.Provider}'.");
        }
    }

    private static string GetClientIp(HttpContext httpContext)
    {
        var cloudflareAddress = httpContext.Request.Headers["CF-Connecting-IP"].ToString();

        if (IPAddress.TryParse(cloudflareAddress, out var address))
            return address.ToString();

        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static string[] NormalizeAllowedFileTypes(string[]? configured)
    {
        var fileTypes = (configured ?? [])
            .Where(fileType => !string.IsNullOrWhiteSpace(fileType))
            .Select(fileType => fileType.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return fileTypes.Length == 0
            ? [.. VideoOptions.DefaultAllowedFileTypes]
            : fileTypes;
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

    public static IEndpointRouteBuilder MapCatalogueEndpoints(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(resultFilter);

        return CatalogueEndpoints.MapCatalogueEndpointsInternal(endpoints, resultFilter);
    }
}
