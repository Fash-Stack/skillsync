using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Logging;

using SkillSync.Catalogue.Contracts.Events;
using SkillSync.Catalogue.Infrastructure.Persistence;

using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Infrastructure.Outbox;

internal sealed partial class OutboxProcessor(
    CatalogueDbContext dbContext,
    IIntegrationEventDispatcher dispatcher,
    ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
    private static readonly Dictionary<string, Func<string, IIntegrationEvent?>> Deserializers = new()
    {
        [typeof(CoursePublishedIntegrationEvent).FullName!] =
            content => JsonSerializer.Deserialize<CoursePublishedIntegrationEvent>(content),

        [typeof(CourseUnpublishedIntegrationEvent).FullName!] =
            content => JsonSerializer.Deserialize<CourseUnpublishedIntegrationEvent>(content),
    };

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        var messages = await dbContext.OutboxMessages
            .Where(messages => messages.ProcessedOnUtc == null && messages.Error == null)
            .OrderBy(messages => messages.OccuredAtUtc)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                var integrationEvent = Deserializers.GetValueOrDefault(message.Type)?.Invoke(message.Content)
                    ?? throw new InvalidOperationException($"Unsupported outbox message type: {message.Type}");

                await dispatcher.DispatchAsync(integrationEvent, cancellationToken);

                message.MarkAsProcessed(DateTimeOffset.UtcNow);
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

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
