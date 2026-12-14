using SkillSync.Payments.Contracts.Events;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.UnitTests.Infrastructure.Outbox;

// Test listener for PaymentSucceeded events. Safe to repeat: the same
// provider reference is recorded only once, like a real listener must do
// when the processor retries (dispatch succeeded but save crashed).
internal sealed class RecordingPaymentSucceededListener : IIntegrationEventConsumer<PaymentSucceededIntegrationEvent>
{
    private readonly HashSet<string> _seenReferences = [];

    public List<PaymentSucceededIntegrationEvent> Received { get; } = [];

    public int FailNextTimes { get; set; }

    public Task Handle(PaymentSucceededIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (FailNextTimes > 0)
        {
            FailNextTimes--;
            throw new InvalidOperationException("Test listener failure.");
        }

        if (_seenReferences.Add(integrationEvent.ProviderReference))
            Received.Add(integrationEvent);

        return Task.CompletedTask;
    }
}
