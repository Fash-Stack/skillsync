namespace SkillSync.Payments.Infrastructure.Overdue;

internal sealed class OverdueJobOptions
{
    public const string SectionName = "Payments:OverdueJob";

    public bool Enabled { get; init; } = true;

    public int IntervalMinutes { get; init; } = 60;
}
