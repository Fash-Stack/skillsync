namespace SkillSync.Payments.Infrastructure.Outbox;

internal sealed class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Content { get; private set; } = null!;
    public DateTimeOffset OccuredAtUtc { get; private set; }
    public int RetryCount { get; private set; }
    public DateTimeOffset? NextAttemptAtUtc { get; private set; }
    public DateTimeOffset? ProcessedOnUtc { get; private set; }
    public string? Error { get; private set; }

    private OutboxMessage()
    {
    }

    public static OutboxMessage Create(string type, string content, DateTimeOffset occuredAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        return new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = type,
            Content = content,
            OccuredAtUtc = occuredAtUtc.ToUniversalTime(),
            NextAttemptAtUtc = occuredAtUtc.ToUniversalTime()
        };
    }

    public void MarkAsProcessed(DateTimeOffset processedOnUtc)
    {
        if (ProcessedOnUtc is not null)
            throw new InvalidOperationException("Outbox message has already been processed");

        ProcessedOnUtc = processedOnUtc.ToUniversalTime();
        Error = null;
    }

    public void MarkAsFailed(string error, DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        RetryCount++;
        Error = error.Length > 4000 ? error[..4000] : error;
        NextAttemptAtUtc = nowUtc.ToUniversalTime() + DelayAfterFailure(RetryCount);
    }

    // Growing waits after each failure: 10s, 1m, 5m, 30m, then hourly.
    internal static TimeSpan DelayAfterFailure(int retryCount) => retryCount switch
    {
        <= 1 => TimeSpan.FromSeconds(10),
        2 => TimeSpan.FromMinutes(1),
        3 => TimeSpan.FromMinutes(5),
        4 => TimeSpan.FromMinutes(30),
        _ => TimeSpan.FromHours(1)
    };

    // Support operation: put a dead (or failed) row back in the queue.
    public void RequeueForRetry(DateTimeOffset nowUtc)
    {
        if (ProcessedOnUtc is not null)
            throw new InvalidOperationException("Outbox message has already been processed");

        RetryCount = 0;
        Error = null;
        NextAttemptAtUtc = nowUtc.ToUniversalTime();
    }
}
