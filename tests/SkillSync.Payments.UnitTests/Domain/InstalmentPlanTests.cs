using SkillSync.Payments.Domain;
using SkillSync.Payments.Domain.Events;

namespace SkillSync.Payments.UnitTests.Domain;

public class InstalmentPlanTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly decimal[] ExpectedEqualPartAmounts = [33.33m, 33.33m, 33.34m];

    private static readonly DateOnly[] ExpectedDueDates =
    [
        new(2026, 2, 1),
        new(2026, 3, 1),
        new(2026, 4, 1)
    ];

    private static InstalmentPlan CreatePlan(decimal total = 100m, int parts = 3)
    {
        var result = InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(total, "NGN"),
            parts,
            new DateOnly(2026, 2, 1),
            Now);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);

        return result.Value;
    }

    [Fact]
    public void Equal_parts_add_up_to_the_price()
    {
        var plan = CreatePlan(100m, 3);

        Assert.Equal(3, plan.Instalments.Count);
        Assert.Equal(100m, plan.Instalments.Sum(instalment => instalment.Amount.Amount));
        Assert.Equal(
            ExpectedEqualPartAmounts,
            plan.Instalments.Select(instalment => instalment.Amount.Amount));
    }

    [Fact]
    public void Due_dates_are_monthly()
    {
        var plan = CreatePlan();

        Assert.Equal(
            ExpectedDueDates,
            plan.Instalments.Select(instalment => instalment.DueDate));
    }

    [Fact]
    public void Payment_raises_exactly_one_event()
    {
        var plan = CreatePlan();
        var first = plan.Instalments.First();

        var result = plan.RecordPayment(first.Number, first.Amount, Now, "ref-1");

        Assert.True(result.IsSuccess);

        var paymentEvent = Assert.IsType<PaymentSucceededDomainEvent>(
            Assert.Single(plan.DomainEvents));

        Assert.Equal(1, paymentEvent.InstalmentNumber);
        Assert.Equal("ref-1", paymentEvent.ProviderReference);
        Assert.Equal(33.33m, paymentEvent.Amount);
        Assert.Equal("NGN", paymentEvent.Currency);
    }

    [Fact]
    public void Wrong_amount_is_refused()
    {
        var plan = CreatePlan();

        var result = plan.RecordPayment(1, Money.Create(1m, "NGN"), Now, "ref-1");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.PaymentAmountMismatch, result.Error);
        Assert.Empty(plan.DomainEvents);
        Assert.All(
            plan.Instalments,
            instalment => Assert.Equal(InstalmentStatus.Pending, instalment.Status));
    }

    [Fact]
    public void Wrong_currency_is_refused()
    {
        var plan = CreatePlan();

        var result = plan.RecordPayment(1, Money.Create(33.33m, "USD"), Now, "ref-1");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.CurrencyMismatch, result.Error);
    }

    [Fact]
    public void Fully_paid_plan_refuses_another_payment()
    {
        var plan = CreatePlan(10m, 2);

        foreach (var instalment in plan.Instalments)
        {
            var result = plan.RecordPayment(
                instalment.Number,
                instalment.Amount,
                Now,
                $"ref-{instalment.Number}");

            Assert.True(result.IsSuccess);
        }

        Assert.Equal(InstalmentPlanStatus.Completed, plan.Status);

        var lateResult = plan.RecordPayment(1, Money.Create(5m, "NGN"), Now, "ref-late");

        Assert.True(lateResult.IsFailure);
        Assert.Equal(PaymentsErrors.PlanCompleted, lateResult.Error);
    }

    [Fact]
    public void Duplicate_provider_reference_is_refused()
    {
        var plan = CreatePlan(10m, 2);

        Assert.True(plan.RecordPayment(
            1,
            plan.Instalments.First().Amount,
            Now,
            "ref-1").IsSuccess);

        var second = plan.Instalments.Skip(1).First();

        var result = plan.RecordPayment(second.Number, second.Amount, Now, "ref-1");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.DuplicateReference, result.Error);
        Assert.Single(plan.DomainEvents);
    }

    [Fact]
    public void Repeated_reference_for_last_instalment_returns_duplicate()
    {
        var plan = CreatePlan(10m, 2);

        foreach (var instalment in plan.Instalments)
        {
            Assert.True(plan.RecordPayment(
                instalment.Number,
                instalment.Amount,
                Now,
                $"ref-{instalment.Number}").IsSuccess);
        }

        Assert.Equal(InstalmentPlanStatus.Completed, plan.Status);

        var last = plan.Instalments.Last();

        var result = plan.RecordPayment(last.Number, last.Amount, Now, "ref-2");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.DuplicateReference, result.Error);
    }

    [Fact]
    public void Late_instalment_becomes_overdue_and_plan_goes_overdue()
    {
        var plan = CreatePlan();

        var changed = plan.MarkOverdueIfLate(new DateOnly(2026, 2, 2));

        Assert.True(changed);
        Assert.Equal(InstalmentStatus.Overdue, plan.Instalments.First().Status);
        Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status);
    }

    [Fact]
    public void Overdue_instalment_can_be_paid_and_is_paid_first()
    {
        var plan = CreatePlan();

        plan.MarkOverdueIfLate(new DateOnly(2026, 2, 2));

        var overdue = plan.Instalments.First();

        Assert.Equal(InstalmentStatus.Overdue, overdue.Status);

        var result = plan.RecordPayment(overdue.Number, overdue.Amount, Now, "ref-1");

        Assert.True(result.IsSuccess);
        Assert.Equal(InstalmentStatus.Paid, overdue.Status);

        var paymentEvent = Assert.IsType<PaymentSucceededDomainEvent>(
            Assert.Single(plan.DomainEvents));

        Assert.Equal(1, paymentEvent.InstalmentNumber);
        Assert.Equal(
            InstalmentStatus.Pending,
            plan.Instalments.Skip(1).First().Status);
    }

    [Fact]
    public void MarkOverdueIfLate_never_changes_completed_plan()
    {
        var plan = CreatePlan(10m, 2);

        foreach (var instalment in plan.Instalments)
        {
            Assert.True(plan.RecordPayment(
                instalment.Number,
                instalment.Amount,
                Now,
                $"ref-{instalment.Number}").IsSuccess);
        }

        Assert.Equal(InstalmentPlanStatus.Completed, plan.Status);

        var changed = plan.MarkOverdueIfLate(new DateOnly(2030, 1, 1));

        Assert.False(changed);
        Assert.Equal(InstalmentPlanStatus.Completed, plan.Status);
        Assert.All(
            plan.Instalments,
            instalment => Assert.Equal(InstalmentStatus.Paid, instalment.Status));
    }

    [Fact]
    public void Fewer_than_two_parts_is_refused()
    {
        var result = InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(100m, "NGN"),
            1,
            new DateOnly(2026, 2, 1),
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.InvalidParts, result.Error);
    }

    [Fact]
    public void Payment_for_already_paid_instalment_is_refused()
    {
        var plan = CreatePlan(10m, 2);

        Assert.True(plan.RecordPayment(1, plan.Instalments.First().Amount, Now, "ref-1").IsSuccess);

        var result = plan.RecordPayment(1, plan.Instalments.First().Amount, Now, "ref-new");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.InstalmentAlreadyPaid, result.Error);
        Assert.Single(plan.DomainEvents);
    }

    [Fact]
    public void Payment_cannot_skip_to_a_later_instalment()
    {
        var plan = CreatePlan(10m, 3);

        var second = plan.Instalments.Skip(1).First();

        var result = plan.RecordPayment(second.Number, second.Amount, Now, "ref-2");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.PaymentOutOfOrder, result.Error);
        Assert.All(
            plan.Instalments,
            instalment => Assert.Equal(InstalmentStatus.Pending, instalment.Status));
    }

    [Fact]
    public void Payment_for_unknown_instalment_number_is_refused()
    {
        var plan = CreatePlan(10m, 2);

        var result = plan.RecordPayment(9, Money.Create(5m, "NGN"), Now, "ref-9");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.InstalmentNotFound, result.Error);
    }

    [Fact]
    public void Duplicate_reference_wins_over_already_paid()
    {
        var plan = CreatePlan(10m, 2);

        Assert.True(plan.RecordPayment(1, plan.Instalments.First().Amount, Now, "ref-1").IsSuccess);

        var result = plan.RecordPayment(1, plan.Instalments.First().Amount, Now, "ref-1");

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.DuplicateReference, result.Error);
    }

    [Fact]
    public void Plan_with_a_zero_part_is_refused()
    {
        var result = InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(0.07m, "NGN"),
            12,
            new DateOnly(2026, 2, 1),
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsErrors.InvalidTotalPrice, result.Error);
    }
}
