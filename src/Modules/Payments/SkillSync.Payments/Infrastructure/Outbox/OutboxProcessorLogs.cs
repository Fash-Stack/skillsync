using Microsoft.Extensions.Logging;

namespace SkillSync.Payments.Infrastructure.Outbox;

internal static partial class OutboxProcessorLogs
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Failed to process outbox message {MessageId}.")]
    public static partial void OutboxMessageFailed(
        ILogger logger,
        Exception exception,
        Guid messageId);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Error,
        Message = "Outbox message {MessageId} of type {MessageType} reached max retries {RetryCount} and will not be retried automatically. Requeue it to try again.")]
    public static partial void OutboxMessageDeadLetter(
        ILogger logger,
        Guid messageId,
        string messageType,
        int retryCount);
}
