using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SkillSync.Identity.Contracts.Events;
using SkillSync.Identity.Infrastructure.Persistence;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Infrastructure.Outbox;

internal sealed partial class OutboxProcessor(
    IdentityDbContext dbContext,
    IIntegrationEventDispatcher dispatcher,
    ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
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

                IIntegrationEvent integrationEvent = message.Type switch
                {
                    var type when type == typeof(UserRegisteredIntegrationEvent).FullName =>
                        JsonSerializer.Deserialize<UserRegisteredIntegrationEvent>(message.Content)
                            ?? throw new InvalidOperationException(
                                "Could not deserialize user registration event."),

                    var type when type == typeof(EmailConfirmationRequestedIntegrationEvent).FullName =>
                        JsonSerializer.Deserialize<EmailConfirmationRequestedIntegrationEvent>(message.Content)
                            ?? throw new InvalidOperationException(
                                "Could not deserialize email confirmation event."),

                    var type when type == typeof(PasswordResetRequestedIntegrationEvent).FullName =>
                        JsonSerializer.Deserialize<PasswordResetRequestedIntegrationEvent>(message.Content)
                            ?? throw new InvalidOperationException(
                                "Could not deserialize password reset event."),

                    _ => throw new InvalidOperationException(
                        $"Unsupported outbox message type: {message.Type}")
                };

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
