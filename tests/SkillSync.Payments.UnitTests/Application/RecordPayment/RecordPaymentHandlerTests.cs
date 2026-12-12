using Microsoft.Extensions.Logging.Abstractions;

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
    private readonly FakePaymentNeedsReviewRepository _reviewRepository = new();
    private readonly FakeTimeProvider _timeProvider = new(UtcNow);

    private RecordPaymentHandler CreateHandler() =>
        new(
            _repository,
            _reviewRepository,
            _timeProvider,
            NullLogger<RecordPaymentHandler>.Instance);

    private static RecordPaymentCommand Command(
        Guid planId,
        int instalmentNumber = 1,
        decimal amount = 5m,
        decimal chargedAmount = 5m,
        string currency = "NGN",
        string reference = "ref-1") =>
        new(planId, instalmentNumber, amount, chargedAmount, currency, reference);

    [Fact]
    public async Task Pays_the_specified_next_instalment()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        var first = plan.Instalments.First();

        var result = await CreateHandler().Handle(
            Command(plan.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(InstalmentStatus.Paid, first.Status);
        Assert.Equal(1, _repository.SaveCount);
        Assert.Empty(_reviewRepository.Stored);
    }

    [Fact]
    public async Task Duplicate_reference_returns_success_without_saving_or_review()
    {
        var plan = CreatePlan();

        Assert.True(plan.RecordPayment(
            1,
            plan.Instalments.First().Amount,
            UtcNow,
            "ref-1").IsSuccess);

        _repository.Seed(plan);
        var second = plan.Instalments.Skip(1).First();

        var result = await CreateHandler().Handle(
            Command(plan.Id, instalmentNumber: 2),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(InstalmentStatus.Pending, second.Status);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Empty(_reviewRepository.Stored);
    }

    [Fact]
    public async Task Unknown_plan_stores_a_review_row_and_succeeds()
    {
        var result = await CreateHandler().Handle(
            Command(Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _repository.SaveCount);

        var review = Assert.Single(_reviewRepository.Stored);
        Assert.Equal(PaymentsApplicationErrors.PlanNotFound.Code, review.Reason);
        Assert.Equal("ref-1", review.Reference);
        Assert.Equal(5m, review.Amount);
        Assert.Equal(PaymentNeedsReviewStatus.Pending, review.Status);
    }

    [Fact]
    public async Task Wrong_amount_stores_a_review_row_and_succeeds()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, amount: 1m, chargedAmount: 1m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _repository.SaveCount);
        Assert.All(
            plan.Instalments,
            instalment => Assert.Equal(InstalmentStatus.Pending, instalment.Status));

        Assert.Equal(
            PaymentsErrors.PaymentAmountMismatch.Code,
            Assert.Single(_reviewRepository.Stored).Reason);
    }

    [Fact]
    public async Task Wrong_currency_stores_a_review_row_and_succeeds()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, currency: "USD"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        Assert.Equal(
            PaymentsErrors.CurrencyMismatch.Code,
            Assert.Single(_reviewRepository.Stored).Reason);
    }

    [Fact]
    public async Task Already_paid_instalment_stores_a_review_row()
    {
        var plan = CreatePlan();

        Assert.True(plan.RecordPayment(
            1,
            plan.Instalments.First().Amount,
            UtcNow,
            "ref-1").IsSuccess);

        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, reference: "ref-new"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        Assert.Equal(
            PaymentsErrors.InstalmentAlreadyPaid.Code,
            Assert.Single(_reviewRepository.Stored).Reason);
    }

    [Fact]
    public async Task Out_of_order_payment_stores_a_review_row()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, instalmentNumber: 2),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            PaymentsErrors.PaymentOutOfOrder.Code,
            Assert.Single(_reviewRepository.Stored).Reason);
    }

    [Fact]
    public async Task Unknown_instalment_number_stores_a_review_row()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, instalmentNumber: 9),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            PaymentsErrors.InstalmentNotFound.Code,
            Assert.Single(_reviewRepository.Stored).Reason);
    }

    [Fact]
    public async Task Completed_plan_stores_a_review_row()
    {
        var plan = CreatePlan();

        Assert.True(plan.RecordPayment(1, plan.Instalments.First().Amount, UtcNow, "ref-1").IsSuccess);
        Assert.True(plan.RecordPayment(2, plan.Instalments.Skip(1).First().Amount, UtcNow, "ref-2").IsSuccess);

        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, instalmentNumber: 2, reference: "ref-late"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            PaymentsErrors.PlanCompleted.Code,
            Assert.Single(_reviewRepository.Stored).Reason);
    }

    [Fact]
    public async Task Partial_charge_stores_a_review_row_with_the_charged_amount()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);

        var result = await CreateHandler().Handle(
            Command(plan.Id, chargedAmount: 4m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _repository.SaveCount);

        var review = Assert.Single(_reviewRepository.Stored);
        Assert.Equal(PaymentsErrors.PaymentAmountMismatch.Code, review.Reason);
        Assert.Equal(4m, review.Amount);
    }

    [Fact]
    public async Task Fee_borne_by_customer_still_pays_the_instalment()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        var first = plan.Instalments.First();

        var result = await CreateHandler().Handle(
            Command(plan.Id, chargedAmount: 6.50m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(InstalmentStatus.Paid, first.Status);
        Assert.Empty(_reviewRepository.Stored);
    }

    [Fact]
    public async Task Review_store_failure_is_returned_as_temporary()
    {
        _reviewRepository.Result = new SaveChangesResult(SaveOutcome.TemporaryError);

        var result = await CreateHandler().Handle(
            Command(Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.TemporaryError, result.Error);
    }

    [Fact]
    public async Task Save_conflict_is_returned_as_conflict_without_review()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        _repository.SaveResult = new SaveChangesResult(SaveOutcome.Conflict);

        var result = await CreateHandler().Handle(
            Command(plan.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.SaveConflict, result.Error);
        Assert.Empty(_reviewRepository.Stored);
    }

    [Fact]
    public async Task Temporary_save_error_is_returned_as_temporary_without_review()
    {
        var plan = CreatePlan();
        _repository.Seed(plan);
        _repository.SaveResult = new SaveChangesResult(SaveOutcome.TemporaryError);

        var result = await CreateHandler().Handle(
            Command(plan.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.TemporaryError, result.Error);
        Assert.Empty(_reviewRepository.Stored);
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
