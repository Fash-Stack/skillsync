using System.Collections.Concurrent;

using SkillSync.Payments.Contracts.Events;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Api.IntegrationTests.Fixtures;

// Test-only listener for PaymentSucceeded events. Registered by ApiFactory.
// Counts every dispatch per provider reference so concurrency tests can
// prove each row was dispatched exactly once. DelayMs widens the race
// window in the two-processor test.
public sealed class RecordingPaymentSucceededListener : IIntegrationEventConsumer<PaymentSucceededIntegrationEvent>
{
    private readonly ConcurrentDictionary<string, int> _countsByReference = new();

    public int DelayMs { get; set; }

    public IReadOnlyDictionary<string, int> CountsByReference => _countsByReference;

    public int CountFor(string providerReference) =>
        _countsByReference.GetValueOrDefault(providerReference);

    public void Clear() => _countsByReference.Clear();

    public async Task Handle(PaymentSucceededIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (DelayMs > 0)
            await Task.Delay(DelayMs, cancellationToken);

        _countsByReference.AddOrUpdate(
            integrationEvent.ProviderReference,
            1,
            (_, count) => count + 1);
    }
}
