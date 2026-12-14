using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Logging;

using SkillSync.Payments.Contracts.Events;
using SkillSync.Payments.Infrastructure.Persistence;

using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Infrastructure.Outbox;

// Runs inside the Worker's OutboxBackgroundService (every 10 seconds).
// A row is marked processed only after every listener succeeds. On
// failure the next attempt is scheduled with growing waits (10s, 1m,
// 5m, 30m, then hourly) in NextAttemptAtUtc; after MaxRetries the row
// stays unprocessed with its error (dead letter) until requeued.
// One broken row never blocks the others in the same batch.
internal sealed partial class OutboxProcessor(
    PaymentsDbContext dbContext,
    IIntegrationEventDispatcher dispatcher,
    ILogger<OutboxProcessor> logger,
    TimeProvider timeProvider) : IOutboxProcessor
{
    internal const int MaxRetries = 10;

    private const int BatchSize = 20;

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        // FOR UPDATE SKIP LOCKED: with two app copies running, each row
        // is locked by one processor only. The other copy skips locked
        // rows instead of waiting or dispatching them twice. Locks are
        // released on commit; on shutdown/cancel the transaction rolls
        // back, nothing is marked, and rows are picked up next cycle.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();

        var messages = await dbContext.OutboxMessages
            .FromSqlInterpolated($"""
                SELECT "Id", "Type", "Content", "OccuredAtUtc", "RetryCount",
                       "NextAttemptAtUtc", "ProcessedOnUtc", "Error"
                FROM payments."OutboxMessage"
                WHERE "ProcessedOnUtc" IS NULL
                  AND "RetryCount" < {MaxRetries}
                  AND ("NextAttemptAtUtc" IS NULL OR "NextAttemptAtUtc" <= {now})
                ORDER BY "OccuredAtUtc"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        await ProcessMessagesAsync(messages, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    internal async Task ProcessMessagesAsync(
        IReadOnlyList<OutboxMessage> messages,
        CancellationToken cancellationToken)
    {
        foreach (var message in messages)
        {
            await ProcessMessageAsync(message, cancellationToken);
        }
    }

    internal async Task ProcessMessageAsync(
        OutboxMessage message,
        CancellationToken cancellationToken)
    {
        if (message.ProcessedOnUtc is not null || message.RetryCount >= MaxRetries)
            return;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var integrationEvent = Deserialize(message);

            await dispatcher.DispatchAsync(integrationEvent, cancellationToken);

            message.MarkAsProcessed(timeProvider.GetUtcNow());
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            OutboxProcessorLogs.OutboxMessageFailed(logger, exception, message.Id);
            message.MarkAsFailed(exception.Message, timeProvider.GetUtcNow());

            if (message.RetryCount >= MaxRetries)
            {
                OutboxProcessorLogs.OutboxMessageDeadLetter(
                    logger, message.Id, message.Type, message.RetryCount);
            }
        }
    }

    private static PaymentSucceededIntegrationEvent Deserialize(OutboxMessage message)
    {
        if (message.Type != typeof(PaymentSucceededIntegrationEvent).FullName)
            throw new InvalidOperationException($"Unsupported outbox message type: {message.Type}");

        return JsonSerializer.Deserialize<PaymentSucceededIntegrationEvent>(message.Content)
               ?? throw new InvalidOperationException("Could not deserialize payment succeeded event.");
    }
}
