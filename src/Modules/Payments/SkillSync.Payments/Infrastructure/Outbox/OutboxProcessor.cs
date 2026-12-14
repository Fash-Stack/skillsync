using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Logging;

using SkillSync.Payments.Contracts.Events;
using SkillSync.Payments.Infrastructure.Persistence;

using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Infrastructure.Outbox;

// Runs inside the Worker's OutboxBackgroundService (every 10 seconds).
// A row is marked processed only after every listener succeeds. On
// failure the retry count grows; after MaxRetries the row stays
// unprocessed with its error (dead letter). One broken row never
// blocks the others in the same batch. Listeners may still run twice
// (crash between dispatch and save), so they must be safe to repeat.
internal sealed partial class OutboxProcessor(
    PaymentsDbContext dbContext,
    IIntegrationEventDispatcher dispatcher,
    ILogger<OutboxProcessor> logger,
    TimeProvider timeProvider) : IOutboxProcessor
{
    internal const int MaxRetries = 5;

    private const int BatchSize = 20;

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        var messages = await dbContext.OutboxMessages
            .Where(message => message.ProcessedOnUtc == null && message.RetryCount < MaxRetries)
            .OrderBy(message => message.OccuredAtUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        await ProcessMessagesAsync(messages, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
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
            message.MarkAsFailed(exception.Message);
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
