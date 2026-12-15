using Microsoft.Extensions.Options;

using SkillSync.Payments.Application;
using SkillSync.Payments.Application.Common;
using SkillSync.Payments.Application.PayInstalment;
using SkillSync.Payments.Domain;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Application.PayInstalment;

public class PayInstalmentHandlerTests
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeInstalmentPlanRepository _repository = new();
    private readonly FakePaymentGateway _gateway = new();

    private PayInstalmentHandler CreateHandler() =>
        new(_repository, _gateway, Options.Create(new PaymentsOptions()));

    [Fact]
    public async Task Owner_pays_the_next_unpaid_instalment()
    {
        var plan = CreatePlan(parts: 3);
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(plan.Id, result.Value.PlanId);
        Assert.Equal(1, result.Value.InstalmentNumber);
        Assert.Equal(400.00m, result.Value.Amount.Amount);
        Assert.Equal("NGN", result.Value.Amount.Currency);
        Assert.Equal("https://pay.example/link", result.Value.PaymentLinkUrl);
        Assert.Equal(0, _repository.SaveCount);

        var request = Assert.Single(_gateway.Requests);
        Assert.Equal(plan.Id, request.PlanId);
        Assert.Equal(plan.StudentId, request.StudentId);
        Assert.Equal(1, request.InstalmentNumber);
        Assert.Equal("student@example.com", request.Email);
        Assert.Equal(result.Value.Reference, request.Reference);
    }

    [Fact]
    public async Task Other_students_plan_is_reported_as_not_found()
    {
        var plan = CreatePlan(parts: 2);
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(Guid.NewGuid(), plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PlanNotFound, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Missing_plan_is_reported_as_not_found()
    {
        var result = await CreateHandler().Handle(
            Command(Guid.NewGuid(), Guid.NewGuid(), instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PlanNotFound, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Skipping_an_unpaid_instalment_is_refused()
    {
        var plan = CreatePlan(parts: 3);
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 2),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InstalmentNotPayable, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Paying_an_already_paid_instalment_is_refused()
    {
        var plan = CreatePlan(parts: 2);
        Pay(plan, 1, "ref-1");
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InstalmentNotPayable, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Fully_paid_plan_is_refused()
    {
        var plan = CreatePlan(parts: 2);
        Pay(plan, 1, "ref-1");
        Pay(plan, 2, "ref-2");
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 2),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.PlanCompleted, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Unknown_instalment_number_returns_not_found()
    {
        var plan = CreatePlan(parts: 2);
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 9),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InstalmentNotFound, result.Error);
        Assert.Empty(_gateway.Requests);
    }

    [Fact]
    public async Task Unsupported_plan_currency_is_refused_before_calling_gateway()
    {
        var plan = CreatePlan(parts: 2, currency: "USD");
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.UnsupportedCurrency, result.Error);
        Assert.Empty(_gateway.Requests);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task Gateway_failure_is_returned_without_saving()
    {
        var plan = CreatePlan(parts: 2);
        _repository.Seed(plan);
        _gateway.Failure = PaymentsApplicationErrors.PaymentGatewayFailed;

        var result = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PaymentGatewayFailed, result.Error);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Single(_gateway.Requests);
    }

    [Fact]
    public async Task Each_attempt_uses_a_new_reference()
    {
        var plan = CreatePlan(parts: 2);
        _repository.Seed(plan);

        var first = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        var second = await CreateHandler().Handle(
            Command(plan.StudentId, plan.Id, instalmentNumber: 1),
            CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.Value.Reference, second.Value.Reference);
        Assert.Equal(2, _gateway.Requests.Count);
    }

    private static PayInstalmentCommand Command(
        Guid studentId,
        Guid planId,
        int instalmentNumber) =>
        new(studentId, "student@example.com", planId, instalmentNumber);

    private static void Pay(InstalmentPlan plan, int number, string reference)
    {
        var instalment = plan.Instalments.Single(item => item.Number == number);

        var result = plan.RecordPayment(instalment.Number, instalment.Amount, UtcNow, reference);

        Assert.True(result.IsSuccess);
    }

    private static InstalmentPlan CreatePlan(int parts, string currency = "NGN")
    {
        var plan = InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(1200m, currency),
            parts,
            new DateOnly(2026, 1, 1),
            UtcNow);

        Assert.True(plan.IsSuccess);
        plan.Value.ClearDomainEvents();

        return plan.Value;
    }
}
