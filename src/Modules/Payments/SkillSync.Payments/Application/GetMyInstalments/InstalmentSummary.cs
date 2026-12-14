namespace SkillSync.Payments.Application.GetMyInstalments;

internal sealed record InstalmentSummary(
    int Number,
    decimal Amount,
    string Currency,
    DateOnly DueDate,
    string Status,
    DateTimeOffset? PaidOn);
