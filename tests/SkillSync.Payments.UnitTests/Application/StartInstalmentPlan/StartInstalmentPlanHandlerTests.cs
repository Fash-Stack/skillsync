using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Contracts;
using SkillSync.Payments.Application;
using SkillSync.Payments.Application.Common;
using SkillSync.Payments.Application.StartInstalmentPlan;
using SkillSync.Payments.Domain;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Application.StartInstalmentPlan;

public class StartInstalmentPlanHandlerTests
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeCatalogueApi _catalogue = new();
    private readonly FakeInstalmentPlanRepository _repository = new();
    private readonly FakePaymentGateway _gateway = new();
    private readonly FakeTimeProvider _timeProvider = new(UtcNow);
    private PaymentsOptions _options = new();

    private StartInstalmentPlanHandler CreateHandler() =>
        new(
            _catalogue,
            _repository,
            _gateway,
            _timeProvider,
            Options.Create(_options),
            NullLogger<StartInstalmentPlanHandler>.Instance);

    private static CourseSummary Course(
        Guid courseId,
        long price = 1000,
        string currency = "NGN") =>
        new(courseId, "Test Course", price, currency, Guid.NewGuid(), "Published");

    [Fact]
    public async Task Uses_catalogue_price_without_unit_conversion()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, price: 1000));

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _repository.SaveCount);

        var savedPlan = await _repository.GetAsync(result.Value.PlanId, CancellationToken.None);
        Assert.NotNull(savedPlan);
        Assert.Equal(1000.00m, savedPlan.TotalPrice.Amount);
        Assert.Equal("NGN", savedPlan.TotalPrice.Currency);

        var request = Assert.Single(_gateway.Requests);
        Assert.Equal(500.00m, request.Amount.Amount);
        Assert.Equal(1, request.InstalmentNumber);
        Assert.Equal(command.Email, request.Email);
        Assert.Equal("https://pay.example/link", result.Value.PaymentLinkUrl);
        Assert.Equal(request.Reference, result.Value.Reference);
        Assert.False(result.Value.ReusedExistingPlan);
        Assert.Equal(2, result.Value.Parts);
        Assert.Equal(500.00m, result.Value.FirstInstalmentAmount.Amount);
    }

    [Fact]
    public async Task Reuses_unpaid_plan_and_creates_a_new_link()
    {
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId));

        var existing = CreatePlan(studentId, courseId, parts: 2);
        _repository.Seed(existing);

        var command = new StartInstalmentPlanCommand(
            studentId,
            "student@example.com",
            courseId,
            3,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(existing.Id, result.Value.PlanId);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Equal(2, existing.Instalments.Count);

        var request = Assert.Single(_gateway.Requests);
        Assert.Equal(existing.Id, request.PlanId);
        Assert.Equal(1, request.InstalmentNumber);
        Assert.True(result.Value.ReusedExistingPlan);
        Assert.Equal(2, result.Value.Parts);
        Assert.Equal(500.00m, result.Value.FirstInstalmentAmount.Amount);
    }

    [Fact]
    public async Task Refuses_when_the_existing_plan_has_a_paid_instalment()
    {
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId));

        var existing = CreatePlan(studentId, courseId, parts: 2);

        Assert.True(existing.RecordPayment(
            1,
            existing.Instalments.First().Amount,
            UtcNow,
            "ref-1").IsSuccess);

        _repository.Seed(existing);

        var command = new StartInstalmentPlanCommand(
            studentId,
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.UnfinishedPlanAlreadyPaid, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Missing_course_is_refused()
    {
        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            Guid.NewGuid(),
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.CourseNotFound, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Gateway_failure_is_returned_after_the_plan_is_saved()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId));
        _gateway.Failure = PaymentsApplicationErrors.TemporaryError;

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.TemporaryError, result.Error);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task Lowercase_catalogue_currency_is_normalised()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, currency: "usd"));
        _options = new PaymentsOptions { SupportedCurrencies = ["NGN", "USD"] };

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var savedPlan = await _repository.GetAsync(result.Value.PlanId, CancellationToken.None);
        Assert.NotNull(savedPlan);
        Assert.Equal("USD", savedPlan.TotalPrice.Currency);
    }

    [Fact]
    public async Task Unsupported_course_currency_is_refused_before_saving_or_calling_gateway()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, currency: "USD"));

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.UnsupportedCurrency, result.Error);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Reused_plan_with_unsupported_currency_is_refused()
    {
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, currency: "USD"));

        _repository.Seed(CreatePlan(studentId, courseId, parts: 2));

        var command = new StartInstalmentPlanCommand(
            studentId,
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.UnsupportedCurrency, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Course_price_above_the_configured_limit_is_refused()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, price: 10_000_001));
        _options = new PaymentsOptions { MaxCoursePrice = 10_000_000 };

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidAmount, result.Error);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Course_price_at_the_configured_limit_is_accepted()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, price: 10_000_000));
        _options = new PaymentsOptions { MaxCoursePrice = 10_000_000 };

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Bad_catalogue_currency_returns_an_error_without_throwing()
    {
        var courseId = Guid.NewGuid();
        _catalogue.Add(Course(courseId, currency: "usd1"));

        var command = new StartInstalmentPlanCommand(
            Guid.NewGuid(),
            "student@example.com",
            courseId,
            2,
            new DateOnly(2026, 1, 1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidCurrency, result.Error);
        Assert.Empty(_gateway.Requests);
        Assert.Equal(0, _repository.SaveCount);
    }

    private static InstalmentPlan CreatePlan(
        Guid studentId,
        Guid courseId,
        int parts) =>
        InstalmentPlan.Create(
            studentId,
            courseId,
            Money.Create(1000m, "NGN"),
            parts,
            new DateOnly(2026, 1, 1),
            UtcNow).Value;
}
