using SkillSync.Payments.Application;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.RecordPayment;
using SkillSync.Payments.Domain;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Application.RecordPayment;

public class RecordPaymentHandlerTests
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeInstalmentPlanRepository _repository = new();
    private readonly FakeTimeProvider _timeProvider = new(UtcNow);

    private RecordPaymentHandler CreateHandler() =>
        new(_repository, _timeProvider);

    [Fact]
    public async Task Pays_the_next_instalment()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        var first = plan.Instalments.First();

        var result = await CreateHandler().Handle(
            new RecordPaymentCommand(plan.Id, first.Amount.Amount, "NGN", "ref-1"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(InstalmentStatus.Paid, first.Status);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task Duplicate_reference_returns_success_without_saving()
    {
        var plan = CreatePlan();

        Assert.True(plan.RecordPayment(
            plan.Instalments.First().Amount,
            UtcNow,
            "ref-1").IsSuccess);

        _repository.Seed(plan);
        var second = plan.Instalments.Skip(1).First();

        var result = await CreateHandler().Handle(
            new RecordPaymentCommand(plan.Id, second.Amount.Amount, "NGN", "ref-1"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(InstalmentStatus.Pending, second.Status);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task Unknown_plan_is_refused()
    {
        var result = await CreateHandler().Handle(
            new RecordPaymentCommand(Guid.NewGuid(), 10m, "NGN", "ref-1"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PlanNotFound, result.Error);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task Wrong_amount_is_refused()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            new RecordPaymentCommand(plan.Id, 1m, "NGN", "ref-1"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.PaymentAmountMismatch, result.Error);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task Save_conflict_is_returned_as_conflict()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        _repository.SaveResult = new SaveChangesResult(SaveOutcome.Conflict);

        var result = await CreateHandler().Handle(
            new RecordPaymentCommand(
                plan.Id,
                plan.Instalments.First().Amount.Amount,
                "NGN",
                "ref-1"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.SaveConflict, result.Error);
    }

    [Fact]
    public async Task Temporary_save_error_is_returned_as_temporary()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        _repository.SaveResult = new SaveChangesResult(SaveOutcome.TemporaryError);

        var result = await CreateHandler().Handle(
            new RecordPaymentCommand(
                plan.Id,
                plan.Instalments.First().Amount.Amount,
                "NGN",
                "ref-1"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.TemporaryError, result.Error);
    }

    private static InstalmentPlan CreatePlan() =>
        InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(10m, "NGN"),
            2,
            new DateOnly(2026, 1, 1),
            UtcNow).Value;
}
