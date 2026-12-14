using SkillSync.Payments.Domain.Events;
using SkillSync.SharedKernel.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Domain;

internal sealed class InstalmentPlan
{
    private readonly List<Instalment> _instalments = [];
    private readonly List<IDomainEvent> _domainEvents = [];

    private InstalmentPlan()
    {
        TotalPrice = null!;
    }

    private InstalmentPlan(
        Guid studentId,
        Guid courseId,
        Money totalPrice,
        DateTimeOffset createdAtUtc)
    {
        Id = Guid.NewGuid();
        StudentId = studentId;
        CourseId = courseId;
        TotalPrice = totalPrice;
        Status = InstalmentPlanStatus.Active;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid CourseId { get; private set; }

    public Money TotalPrice { get; private set; }

    public InstalmentPlanStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<Instalment> Instalments => _instalments.AsReadOnly();

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public static Result<InstalmentPlan> Create(
        Guid studentId,
        Guid courseId,
        Money totalPrice,
        int parts,
        DateOnly firstDueDate,
        DateTimeOffset createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(totalPrice);

        if (studentId == Guid.Empty)
        {
            throw new ArgumentException(
                "The student id must not be empty.",
                nameof(studentId));
        }

        if (courseId == Guid.Empty)
        {
            throw new ArgumentException(
                "The course id must not be empty.",
                nameof(courseId));
        }

        if (parts < 2)
        {
            return Result.Failure<InstalmentPlan>(PaymentsErrors.InvalidParts);
        }

        if (totalPrice.Amount <= 0)
        {
            return Result.Failure<InstalmentPlan>(PaymentsErrors.InvalidTotalPrice);
        }

        var equalPart = Math.Round(
            totalPrice.Amount / parts,
            2,
            MidpointRounding.AwayFromZero);

        if (equalPart <= 0)
        {
            return Result.Failure<InstalmentPlan>(PaymentsErrors.InvalidTotalPrice);
        }

        var amounts = new decimal[parts];
        var allocated = 0m;

        for (var index = 0; index < parts; index++)
        {
            var amount = index == parts - 1
                ? totalPrice.Amount - allocated
                : equalPart;

            amounts[index] = amount;
            allocated += amount;
        }

        if (amounts.Any(amount => amount <= 0))
        {
            return Result.Failure<InstalmentPlan>(PaymentsErrors.InvalidTotalPrice);
        }

        var plan = new InstalmentPlan(studentId, courseId, totalPrice, createdAtUtc);

        for (var index = 0; index < parts; index++)
        {
            plan._instalments.Add(Instalment.Create(
                index + 1,
                firstDueDate.AddMonths(index),
                Money.Create(amounts[index], totalPrice.Currency)));
        }

        return Result.Success(plan);
    }

    public Result RecordPayment(
        int instalmentNumber,
        Money amount,
        DateTimeOffset paidOnUtc,
        string providerReference)
    {
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerReference);

        if (instalmentNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instalmentNumber),
                "The instalment number must be at least one.");
        }

        var referenceAlreadyUsed = _instalments.Any(instalment =>
            instalment.Status == InstalmentStatus.Paid &&
            string.Equals(
                instalment.ProviderReference,
                providerReference,
                StringComparison.Ordinal));

        if (referenceAlreadyUsed)
        {
            return Result.Failure(PaymentsErrors.DuplicateReference);
        }

        if (Status == InstalmentPlanStatus.Completed)
        {
            return Result.Failure(PaymentsErrors.PlanCompleted);
        }

        var target = _instalments
            .FirstOrDefault(instalment => instalment.Number == instalmentNumber);

        if (target is null)
        {
            return Result.Failure(PaymentsErrors.InstalmentNotFound);
        }

        if (target.Status == InstalmentStatus.Paid)
        {
            return Result.Failure(PaymentsErrors.InstalmentAlreadyPaid);
        }

        var nextUnpaid = _instalments
            .Where(instalment => instalment.Status != InstalmentStatus.Paid)
            .OrderBy(instalment => instalment.Number)
            .FirstOrDefault();

        if (nextUnpaid is null)
        {
            return Result.Failure(PaymentsErrors.PlanCompleted);
        }

        if (nextUnpaid.Number != target.Number)
        {
            return Result.Failure(PaymentsErrors.PaymentOutOfOrder);
        }

        if (!TotalPrice.IsSameCurrencyAs(amount))
        {
            return Result.Failure(PaymentsErrors.CurrencyMismatch);
        }

        if (amount.Amount != target.Amount.Amount)
        {
            return Result.Failure(PaymentsErrors.PaymentAmountMismatch);
        }

        target.MarkPaid(paidOnUtc, providerReference);

        _domainEvents.Add(new PaymentSucceededDomainEvent(
            Guid.NewGuid(),
            Id,
            StudentId,
            CourseId,
            target.Number,
            amount.Amount,
            amount.Currency,
            providerReference,
            paidOnUtc.UtcDateTime));

        UpdateStatus();

        return Result.Success();
    }

    public bool MarkOverdueIfLate(DateOnly today)
    {
        if (Status == InstalmentPlanStatus.Completed)
        {
            return false;
        }

        var changed = false;

        foreach (var instalment in _instalments)
        {
            if (instalment.Status == InstalmentStatus.Pending &&
                instalment.DueDate < today)
            {
                instalment.MarkOverdue();
                changed = true;
            }
        }

        if (changed)
        {
            UpdateStatus();
        }

        return changed;
    }

    // Self-healing: derives the plan status from its instalments and
    // returns true when the stored status was wrong (for example plan
    // Active while an instalment is Overdue after a concurrent payment).
    public bool RecomputeStatus()
    {
        var previousStatus = Status;

        UpdateStatus();

        return Status != previousStatus;
    }

    public void ClearDomainEvents() => _domainEvents.Clear();

    private void UpdateStatus()
    {
        if (_instalments.All(instalment => instalment.Status == InstalmentStatus.Paid))
        {
            Status = InstalmentPlanStatus.Completed;
            return;
        }

        Status = _instalments.Any(instalment =>
            instalment.Status == InstalmentStatus.Overdue)
            ? InstalmentPlanStatus.Overdue
            : InstalmentPlanStatus.Active;
    }
}
