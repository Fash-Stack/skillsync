using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using NSubstitute;

using SkillSync.Identity.Application.Abstractions;
using SkillSync.Identity.Infrastructure.Email;

namespace SkillSync.Identity.UnitTests.Infrastructure.Email;

public class EmailSenderRegistrationTests
{
    [Fact]
    public void AddIdentityModule_InProductionWithFakeSender_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddIdentityModule(
                CreateConfiguration("Fake"),
                CreateEnvironment(Environments.Production)));

        Assert.Contains(
            "fake email sender",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AddIdentityModule_InProductionWithoutProvider_Throws()
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddIdentityModule(
                CreateConfiguration(provider: null),
                CreateEnvironment(Environments.Production)));
    }

    [Fact]
    public void AddIdentityModule_WithResendAndMissingApiKey_Throws()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddIdentityModule(
                CreateConfiguration("Resend"),
                CreateEnvironment(Environments.Production)));

        Assert.Contains(
            "Email:Resend:ApiKey",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AddIdentityModule_InDevelopmentWithFakeSender_UsesFakeSender()
    {
        var services = new ServiceCollection();

        services.AddIdentityModule(
            CreateConfiguration("Fake"),
            CreateEnvironment(Environments.Development));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

        Assert.IsType<FakeEmailSender>(sender);
    }

    private static IConfiguration CreateConfiguration(string? provider)
    {
        var values = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "tests",
            ["Jwt:Audience"] = "tests",
            ["Jwt:SecretKey"] = Convert.ToBase64String(new byte[32]),
            ["ConnectionStrings:DefaultConnection"] =
                "Host=localhost;Database=tests;Username=tests;Password=tests",
            ["Email:WebAppBaseUrl"] = "https://web.example.com"
        };

        if (provider is not null)
            values["Email:Provider"] = provider;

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
