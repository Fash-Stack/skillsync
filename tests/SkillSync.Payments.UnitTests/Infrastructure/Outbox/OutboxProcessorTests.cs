using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using SkillSync.Payments.Contracts.Events;
using SkillSync.Payments.Infrastructure.Outbox;
using SkillSync.Payments.UnitTests.Application.Fakes;

using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.UnitTests.Infrastructure.Outbox;

public class OutboxProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private readonly RecordingPaymentSucceededListener _listener = new();

    [Fact]
    public async Task ProcessMessage_WhenListenerSucceeds_MarksProcessedAndListenerGetsAmountAndCurrency()
    {
        var message = CreateMessage("ref-1");

        await CreateProcessor().ProcessMessageAsync(message, CancellationToken.None);

        Assert.NotNull(message.ProcessedOnUtc);
        Assert.Equal(Now, message.ProcessedOnUtc);
        Assert.Null(message.Error);
        Assert.Single(_listener.Received);
        Assert.Equal(250.00m, _listener.Received[0].Amount);
        Assert.Equal("NGN", _listener.Received[0].Currency);
    }

    [Fact]
    public async Task ProcessMessage_WhenListenerFails_RetryCountGrowsAndRowStaysUnprocessed()
    {
        _listener.FailNextTimes = 1;
        var message = CreateMessage("ref-2");
        var processor = CreateProcessor();

        await processor.ProcessMessageAsync(message, CancellationToken.None);

        Assert.Null(message.ProcessedOnUtc);
        Assert.Equal(1, message.RetryCount);
        Assert.Equal(Now.AddSeconds(10), message.NextAttemptAtUtc);
        Assert.Contains("Test listener failure", message.Error, StringComparison.Ordinal);

        await processor.ProcessMessageAsync(message, CancellationToken.None);

        Assert.NotNull(message.ProcessedOnUtc);
        Assert.Null(message.Error);
        Assert.Equal(1, message.RetryCount);
        Assert.Single(_listener.Received);
    }

    [Fact]
    public async Task ProcessMessages_WhenFirstMessageIsBroken_SecondMessageStillProcessed()
    {
        var poison = OutboxMessage.Create(
            "Unknown.Type",
            "{}",
            Now);
        var good = CreateMessage("ref-3");

        await CreateProcessor().ProcessMessagesAsync([poison, good], CancellationToken.None);

        Assert.Null(poison.ProcessedOnUtc);
        Assert.Equal(1, poison.RetryCount);
        Assert.NotNull(good.ProcessedOnUtc);
        Assert.Single(_listener.Received);
    }

    [Fact]
    public async Task ProcessMessage_WhenSamePaymentDeliveredTwice_ListenerRecordsItOnce()
    {
        var processor = CreateProcessor();
        var first = CreateMessage("ref-duplicate");
        var second = CreateMessage("ref-duplicate");

        await processor.ProcessMessageAsync(first, CancellationToken.None);
        await processor.ProcessMessageAsync(second, CancellationToken.None);

        Assert.NotNull(first.ProcessedOnUtc);
        Assert.NotNull(second.ProcessedOnUtc);
        Assert.Single(_listener.Received);
    }

    [Fact]
    public async Task ProcessMessage_AfterMaxRetries_DoesNotCallListenerAgain()
    {
        _listener.FailNextTimes = 100;
        var message = CreateMessage("ref-poison");
        var processor = CreateProcessor();

        for (var attempt = 0; attempt < OutboxProcessor.MaxRetries; attempt++)
            await processor.ProcessMessageAsync(message, CancellationToken.None);

        Assert.Equal(OutboxProcessor.MaxRetries, message.RetryCount);
        Assert.Null(message.ProcessedOnUtc);

        _listener.FailNextTimes = 0;
        await processor.ProcessMessageAsync(message, CancellationToken.None);

        Assert.Null(message.ProcessedOnUtc);
        Assert.Empty(_listener.Received);
    }

    [Fact]
    public async Task ProcessMessage_WhenListenerKeepsFailing_WaitsGrowThenStayHourly()
    {
        _listener.FailNextTimes = 100;
        var message = CreateMessage("ref-backoff");
        var processor = CreateProcessor();

        TimeSpan[] expectedWaits =
        [
            TimeSpan.FromSeconds(10),
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(30),
            TimeSpan.FromHours(1),
            TimeSpan.FromHours(1)
        ];

        foreach (var expectedWait in expectedWaits)
        {
            await processor.ProcessMessageAsync(message, CancellationToken.None);
            Assert.Equal(Now + expectedWait, message.NextAttemptAtUtc);
        }
    }

    [Fact]
    public async Task RequeueForRetry_WhenDeadRowIsRequeued_CanBeProcessedAgain()
    {
        _listener.FailNextTimes = OutboxProcessor.MaxRetries;
        var message = CreateMessage("ref-requeue");
        var processor = CreateProcessor();

        for (var attempt = 0; attempt < OutboxProcessor.MaxRetries; attempt++)
            await processor.ProcessMessageAsync(message, CancellationToken.None);

        Assert.Equal(OutboxProcessor.MaxRetries, message.RetryCount);
        Assert.NotNull(message.Error);

        message.RequeueForRetry(Now.AddHours(2));

        Assert.Equal(0, message.RetryCount);
        Assert.Null(message.Error);
        Assert.Equal(Now.AddHours(2), message.NextAttemptAtUtc);

        await processor.ProcessMessageAsync(message, CancellationToken.None);

        Assert.NotNull(message.ProcessedOnUtc);
        Assert.Single(_listener.Received);
    }

    [Fact]
    public async Task RequeueForRetry_WhenAlreadyProcessed_Throws()
    {
        var message = CreateMessage("ref-done");
        await CreateProcessor().ProcessMessageAsync(message, CancellationToken.None);
        Assert.NotNull(message.ProcessedOnUtc);

        Assert.Throws<InvalidOperationException>(() => message.RequeueForRetry(Now));
    }

    [Fact]
    public async Task ProcessMessage_WhenCancelled_StopsCleanlyAndLeavesRowUntouched()
    {
        var message = CreateMessage("ref-cancelled");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateProcessor().ProcessMessageAsync(message, cancellation.Token));

        Assert.Null(message.ProcessedOnUtc);
        Assert.Equal(0, message.RetryCount);
        Assert.Null(message.Error);
        Assert.Equal(Now, message.NextAttemptAtUtc);
        Assert.Empty(_listener.Received);
    }

    [Fact]
    public async Task ProcessMessage_WhenRowReachesMaxRetries_LogsDeadLetterOnceWithIdAndType()
    {
        _listener.FailNextTimes = 100;
        var message = CreateMessage("ref-dead-log");
        var logger = new CapturingLogger();
        var processor = new OutboxProcessor(
            null!,
            new ListenerDispatcher(_listener),
            logger,
            new FakeTimeProvider(Now));

        for (var attempt = 0; attempt < OutboxProcessor.MaxRetries + 2; attempt++)
            await processor.ProcessMessageAsync(message, CancellationToken.None);

        var deadLogs = logger.Entries
            .Where(entry => entry.Message.Contains("reached max retries", StringComparison.Ordinal))
            .ToList();

        var deadLog = Assert.Single(deadLogs);
        Assert.Equal(LogLevel.Error, deadLog.Level);
        Assert.Contains(message.Id.ToString(), deadLog.Message, StringComparison.Ordinal);
        Assert.Contains(typeof(PaymentSucceededIntegrationEvent).FullName!, deadLog.Message, StringComparison.Ordinal);
    }

    private OutboxProcessor CreateProcessor() =>
        new(
            null!,
            new ListenerDispatcher(_listener),
            NullLogger<OutboxProcessor>.Instance,
            new FakeTimeProvider(Now));

    private static OutboxMessage CreateMessage(string providerReference)
    {
        var integrationEvent = new PaymentSucceededIntegrationEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            250.00m,
            "NGN",
            providerReference,
            Now);

        return OutboxMessage.Create(
            typeof(PaymentSucceededIntegrationEvent).FullName!,
            JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
            Now);
    }

    private sealed class CapturingLogger : ILogger<OutboxProcessor>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            where TState : notnull =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed class ListenerDispatcher(RecordingPaymentSucceededListener listener) : IIntegrationEventDispatcher
    {
        public async Task DispatchAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        {
            if (integrationEvent is PaymentSucceededIntegrationEvent paymentSucceeded)
                await listener.Handle(paymentSucceeded, cancellationToken);
        }
    }
}
