namespace SkillSync.Payments.Application.Common;

internal static class WestAfricaTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(1);

    public static DateOnly Today(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        return DateOnly.FromDateTime(
            timeProvider.GetUtcNow().ToOffset(Offset).DateTime);
    }
}
