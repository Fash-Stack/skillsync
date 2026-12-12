namespace SkillSync.Payments.Domain;

internal sealed class Instalment
{
    private Instalment()
    {
        Amount = null!;
    }

    private Instalment(int number, DateOnly dueDate, Money amount)
    {
        Number = number;
        DueDate = dueDate;
        Amount = amount;
        Status = InstalmentStatus.Pending;
    }

    public int Number { get; private set; }

    public DateOnly DueDate { get; private set; }

    public Money Amount { get; private set; }

    public InstalmentStatus Status { get; private set; }

    public DateTimeOffset? PaidOn { get; private set; }

    public string? ProviderReference { get; private set; }

    public uint Version { get; private set; }

    internal static Instalment Create(int number, DateOnly dueDate, Money amount)
    {
        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(number),
                "The instalment number must be at least one.");
        }

        ArgumentNullException.ThrowIfNull(amount);

        return new Instalment(number, dueDate, amount);
    }

    internal void MarkPaid(DateTimeOffset paidOnUtc, string providerReference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerReference);

        Status = InstalmentStatus.Paid;
        PaidOn = paidOnUtc.ToUniversalTime();
        ProviderReference = providerReference;
    }

    internal void MarkOverdue()
    {
        if (Status == InstalmentStatus.Pending)
        {
            Status = InstalmentStatus.Overdue;
        }
    }
}
