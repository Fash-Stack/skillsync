using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

using SkillSync.Payments;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Infrastructure.Outbox;
using SkillSync.Payments.Infrastructure.Overdue;
using SkillSync.Payments.Infrastructure.Paystack;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.UnitTests;

public class PaymentsModuleTests
{
    [Fact]
    public void Paystack_without_secret_key_fails_at_startup()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration(
            ("Payments:Provider", "Paystack"));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddPaymentsModule(configuration, new TestHostEnvironment()));

        Assert.Contains("Payments:Paystack:SecretKey", exception.Message);
    }

    [Fact]
    public void Fake_provider_in_production_fails_at_startup()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration(
            ("Payments:Provider", "Fake"));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddPaymentsModule(
                configuration,
                new TestHostEnvironment { EnvironmentName = "Production" }));

        Assert.Contains("fake payment gateway", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unsupported_provider_fails_at_startup()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration(
            ("Payments:Provider", "Stripe"));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddPaymentsModule(configuration, new TestHostEnvironment()));

        Assert.Contains("Unsupported payments provider", exception.Message);
    }

    [Fact]
    public void Paystack_with_secret_key_registers_gateway()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration(
            ("Payments:Provider", "Paystack"),
            ("Payments:Paystack:SecretKey", "sk_test_secret"));

        services.AddPaymentsModule(configuration, new TestHostEnvironment());

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IPaymentGateway) &&
            (descriptor.ImplementationType == typeof(PaystackGateway) ||
             descriptor.ImplementationFactory is not null));
    }

    [Fact]
    public void Fake_provider_defaults_outside_production_without_key()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration();

        services.AddPaymentsModule(configuration, new TestHostEnvironment());

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IPaymentGateway) &&
            descriptor.ImplementationType == typeof(FakePaymentGateway));
    }

    [Fact]
    public void Registers_payments_outbox_processor()
    {
        var services = new ServiceCollection();

        services.AddPaymentsModule(BuildConfiguration(), new TestHostEnvironment());

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IOutboxProcessor) &&
            descriptor.ImplementationType == typeof(OutboxProcessor));
    }

    [Fact]
    public void Registers_overdue_processor_and_hosted_service_by_default()
    {
        var services = new ServiceCollection();

        services.AddPaymentsModule(BuildConfiguration(), new TestHostEnvironment());

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(SkillSync.Payments.Application.Abstractions.IOverdueInstalmentProcessor) &&
            descriptor.ImplementationType == typeof(OverdueInstalmentProcessor));
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService) &&
            descriptor.ImplementationType == typeof(OverdueInstalmentBackgroundService));
    }

    [Fact]
    public void Overdue_job_disabled_does_not_register_hosted_service()
    {
        var services = new ServiceCollection();

        services.AddPaymentsModule(
            BuildConfiguration(("Payments:OverdueJob:Enabled", "false")),
            new TestHostEnvironment());

        Assert.DoesNotContain(services, descriptor =>
            descriptor.ImplementationType == typeof(OverdueInstalmentBackgroundService));
    }

    [Fact]
    public void Overdue_job_with_non_positive_interval_fails_at_startup()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddPaymentsModule(
                BuildConfiguration(("Payments:OverdueJob:IntervalMinutes", "0")),
                new TestHostEnvironment()));

        Assert.Contains("Payments:OverdueJob:IntervalMinutes", exception.Message);
    }

    private static IConfiguration BuildConfiguration(
        params (string Key, string Value)[] values)
    {
        var data = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                "Host=localhost;Database=payments;Username=test;Password=test"
        };

        foreach (var (key, value) in values)
        {
            data[key] = value;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(data)
            .Build();
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";

        public string ApplicationName { get; set; } = "SkillSync.Payments.UnitTests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
