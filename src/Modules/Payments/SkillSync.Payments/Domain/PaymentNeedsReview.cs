namespace SkillSync.Payments.Domain;

internal sealed class PaymentNeedsReview
{
    private PaymentNeedsReview()
    {
        Reference = null!;
        Currency = null!;
        Reason = null!;
    }

    private PaymentNeedsReview(
        Guid planId,
        int instalmentNumber,
        decimal amount,
        string currency,
        string reference,
        string reason,
        DateTimeOffset receivedAtUtc)
    {
        Id = Guid.NewGuid();
        PlanId = planId;
        InstalmentNumber = instalmentNumber;
        Amount = amount;
        Currency = currency;
        Reference = reference;
        Reason = reason;
        ReceivedAtUtc = receivedAtUtc.ToUniversalTime();
        Status = PaymentNeedsReviewStatus.Pending;
    }

    public Guid Id { get; private set; }

    public string Reference { get; private set; }

    public Guid PlanId { get; private set; }

    public int InstalmentNumber { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; }

    public string Reason { get; private set; }

    public DateTimeOffset ReceivedAtUtc { get; private set; }

    public PaymentNeedsReviewStatus Status { get; private set; }

    public static PaymentNeedsReview Create(
        Guid planId,
        int instalmentNumber,
        decimal amount,
        string currency,
        string reference,
        string reason,
        DateTimeOffset receivedAtUtc)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException(
                "The plan id must not be empty.",
                nameof(planId));
        }

        if (instalmentNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instalmentNumber),
                "The instalment number must be at least one.");
        }

        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                "The amount must not be negative.");
        }

        ArgumentNullException.ThrowIfNull(currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new PaymentNeedsReview(
            planId,
            instalmentNumber,
            amount,
            currency,
            reference,
            reason,
            receivedAtUtc);
    }
}
