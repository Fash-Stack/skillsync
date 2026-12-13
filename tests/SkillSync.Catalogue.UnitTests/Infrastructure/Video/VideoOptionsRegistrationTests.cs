using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Infrastructure.Video;

namespace SkillSync.Catalogue.UnitTests.Infrastructure.Video;

public class VideoOptionsRegistrationTests
{
    [Fact]
    public void AddCatalogueModule_WithMuxAndMissingCorsOrigin_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration(
                    "Mux",
                    tokenId: "token-id",
                tokenSecret: "token-secret",
                    webhookSecret: "secret",
                    corsOrigin: null),
                CreateEnvironment(Environments.Development)));

        Assert.Contains("CorsOrigin", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddCatalogueModule_WithMuxAndCorsOrigin_Starts()
    {
        var services = new ServiceCollection();

        services.AddCatalogueModule(
            CreateConfiguration(
                "Mux",
                tokenId: "token-id",
                tokenSecret: "token-secret",
                webhookSecret: "secret",
                corsOrigin: "https://example.com"),
            CreateEnvironment(Environments.Development));

        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<VideoOptions>>().Value;

        Assert.Equal("https://example.com", options.CorsOrigin);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void AddCatalogueModule_WithNonPositiveMaxUploadSize_Throws(string value)
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration("Fake", maxUploadSizeBytes: value),
                CreateEnvironment(Environments.Development)));

        Assert.Contains("MaxUploadSizeBytes", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void AddCatalogueModule_WithNonPositiveProcessingTimeout_Throws(string value)
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration("Fake", processingTimeoutMinutes: value),
                CreateEnvironment(Environments.Development)));

        Assert.Contains("ProcessingTimeoutMinutes", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddCatalogueModule_WithConfiguredFileTypes_ReplacesDefaultsAndRemovesDuplicates()
    {
        var services = new ServiceCollection();

        services.AddCatalogueModule(
            CreateConfiguration(
                "Fake",
                allowedFileTypes: ["video/mp4", "video/mp4", "video/x-custom", "VIDEO/MP4"]),
            CreateEnvironment(Environments.Development));

        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<VideoOptions>>().Value;

        Assert.Equal(
            ["video/mp4", "video/x-custom"],
            options.AllowedFileTypes);
    }

    [Fact]
    public void AddCatalogueModule_WithVideoSectionButNoAllowedFileTypes_UsesDefaults()
    {
        var services = new ServiceCollection();

        services.AddCatalogueModule(
            CreateConfiguration("Fake"),
            CreateEnvironment(Environments.Development));

        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<VideoOptions>>().Value;

        Assert.Equal(VideoOptions.DefaultAllowedFileTypes, options.AllowedFileTypes);
    }

    [Fact]
    public void AddCatalogueModule_InDevelopmentWithFake_StartsAndUsesFakeVideoService()
    {
        var services = new ServiceCollection();

        services.AddCatalogueModule(
            CreateConfiguration("Fake"),
            CreateEnvironment(Environments.Development));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var videoService = scope.ServiceProvider.GetRequiredService<IVideoService>();

        Assert.IsType<FakeVideoService>(videoService);
    }

    [Fact]
    public void AddCatalogueModule_WithFakeInProduction_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration("Fake"),
                CreateEnvironment(Environments.Production)));

        Assert.Contains("production", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AddCatalogueModule_WithMuxAndMissingTokenId_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration(
                    "Mux",
                    tokenSecret: "token-secret",
                    webhookSecret: "secret",
                    corsOrigin: "https://example.com"),
                CreateEnvironment(Environments.Development)));

        Assert.Contains("Video:TokenId", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddCatalogueModule_WithMuxAndMissingTokenSecret_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration(
                    "Mux",
                    tokenId: "token-id",
                    webhookSecret: "secret",
                    corsOrigin: "https://example.com"),
                CreateEnvironment(Environments.Development)));

        Assert.Contains("Video:TokenSecret", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddCatalogueModule_WithUseTestAssetsInProduction_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogueModule(
                CreateConfiguration(
                    "Mux",
                    tokenId: "token-id",
                    tokenSecret: "token-secret",
                    webhookSecret: "secret",
                    corsOrigin: "https://example.com",
                    useTestAssets: true),
                CreateEnvironment(Environments.Production)));

        Assert.Contains("UseTestAssets", exception.Message, StringComparison.Ordinal);
    }

    private static IConfiguration CreateConfiguration(
        string provider,
        string? tokenId = null,
        string? tokenSecret = null,
        string? webhookSecret = null,
        string? corsOrigin = null,
        string? maxUploadSizeBytes = null,
        string? processingTimeoutMinutes = null,
        string[]? allowedFileTypes = null,
        bool useTestAssets = false)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                "Host=localhost;Database=tests;Username=tests",
            ["Video:Provider"] = provider
        };

        if (tokenId is not null)
            values["Video:TokenId"] = tokenId;

        if (tokenSecret is not null)
            values["Video:TokenSecret"] = tokenSecret;

        if (webhookSecret is not null)
            values["Video:WebhookSigningSecret"] = webhookSecret;

        if (corsOrigin is not null)
            values["Video:CorsOrigin"] = corsOrigin;

        if (maxUploadSizeBytes is not null)
            values["Video:MaxUploadSizeBytes"] = maxUploadSizeBytes;

        if (processingTimeoutMinutes is not null)
            values["Video:ProcessingTimeoutMinutes"] = processingTimeoutMinutes;

        if (useTestAssets)
            values["Video:UseTestAssets"] = "true";

        if (allowedFileTypes is not null)
        {
            for (var index = 0; index < allowedFileTypes.Length; index++)
                values[$"Video:AllowedFileTypes:{index}"] = allowedFileTypes[index];
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }

    private static IHostEnvironment CreateEnvironment(string name)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(name);

        return environment;
    }
}
