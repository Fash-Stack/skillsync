using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Api.IntegrationTests.Fixtures;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.Common;
using SkillSync.Payments.Contracts.Events;
using SkillSync.Payments.Domain;
using SkillSync.Payments.Infrastructure.Outbox;
using SkillSync.Payments.Infrastructure.Persistence;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Api.IntegrationTests.Payments;

public class PaymentsPersistenceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Plan_round_trips_money_and_instalments()
    {
        var plan = CreatePlan(Guid.NewGuid(), Guid.NewGuid());

        await using (var dbContext = CreateDbContext())
        {
            dbContext.InstalmentPlans.Add(plan);
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = CreateDbContext())
        {
            var loaded = await dbContext.InstalmentPlans
                .Include(candidate => candidate.Instalments)
                .SingleAsync(candidate => candidate.Id == plan.Id);

            Assert.Equal(1000.00m, loaded.TotalPrice.Amount);
            Assert.Equal("NGN", loaded.TotalPrice.Currency);
            Assert.Equal(InstalmentPlanStatus.Active, loaded.Status);
            Assert.Equal(2, loaded.Instalments.Count);

            var first = loaded.Instalments
                .OrderBy(instalment => instalment.Number)
                .First();

            Assert.Equal(500.00m, first.Amount.Amount);
            Assert.Equal("NGN", first.Amount.Currency);
            Assert.Equal(new DateOnly(2026, 1, 1), first.DueDate);
        }
    }

    [Fact]
    public async Task Second_unfinished_plan_for_same_student_and_course_is_a_conflict()
    {
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();

        await using var dbContext = CreateDbContext();

        var repository = new InstalmentPlanRepository(dbContext);

        var first = CreatePlan(studentId, courseId);
        repository.Add(first);
        Assert.True((await repository.SaveChangesAsync(first, CancellationToken.None)).IsSuccess);

        var second = CreatePlan(studentId, courseId);
        repository.Add(second);
        var result = await repository.SaveChangesAsync(second, CancellationToken.None);

        Assert.True(result.IsConflict);
    }

    [Fact]
    public async Task Completed_plan_allows_a_new_plan_for_same_student_and_course()
    {
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();

        await using var dbContext = CreateDbContext();

        var repository = new InstalmentPlanRepository(dbContext);

        var plan = CreatePlan(studentId, courseId);

        foreach (var instalment in plan.Instalments.OrderBy(item => item.Number))
        {
            Assert.True(plan.RecordPayment(
                instalment.Number,
                instalment.Amount,
                UtcNow,
                $"ref-{instalment.Number}").IsSuccess);
        }

        Assert.Equal(InstalmentPlanStatus.Completed, plan.Status);

        repository.Add(plan);
        Assert.True((await repository.SaveChangesAsync(plan, CancellationToken.None)).IsSuccess);

        var second = CreatePlan(studentId, courseId);
        repository.Add(second);

        Assert.True((await repository.SaveChangesAsync(second, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Duplicate_provider_reference_is_a_conflict()
    {
        await using var dbContext = CreateDbContext();

        var repository = new InstalmentPlanRepository(dbContext);

        var first = CreatePlan(Guid.NewGuid(), Guid.NewGuid());
        Assert.True(first.RecordPayment(
            1,
            first.Instalments.First().Amount,
            UtcNow,
            "shared-reference").IsSuccess);

        repository.Add(first);
        Assert.True((await repository.SaveChangesAsync(first, CancellationToken.None)).IsSuccess);

        var second = CreatePlan(Guid.NewGuid(), Guid.NewGuid());
        Assert.True(second.RecordPayment(
            1,
            second.Instalments.First().Amount,
            UtcNow,
            "shared-reference").IsSuccess);

        repository.Add(second);
        var result = await repository.SaveChangesAsync(second, CancellationToken.None);

        Assert.True(result.IsConflict);
    }

    [Fact]
    public async Task Concurrent_payments_on_the_same_instalment_conflict()
    {
        var plan = CreatePlan(Guid.NewGuid(), Guid.NewGuid());

        await using (var seedContext = CreateDbContext())
        {
            seedContext.InstalmentPlans.Add(plan);
            await seedContext.SaveChangesAsync();
        }

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var firstRepository = new InstalmentPlanRepository(firstContext);
        var secondRepository = new InstalmentPlanRepository(secondContext);

        var firstPlan = await firstRepository.GetAsync(plan.Id, CancellationToken.None);
        var secondPlan = await secondRepository.GetAsync(plan.Id, CancellationToken.None);

        Assert.NotNull(firstPlan);
        Assert.NotNull(secondPlan);

        Assert.True(firstPlan!.RecordPayment(
            1,
            firstPlan.Instalments.First().Amount,
            UtcNow,
            "first-reference").IsSuccess);

        Assert.True(secondPlan!.RecordPayment(
            1,
            secondPlan.Instalments.First().Amount,
            UtcNow,
            "second-reference").IsSuccess);

        Assert.True((await firstRepository.SaveChangesAsync(
            firstPlan,
            CancellationToken.None)).IsSuccess);

        var result = await secondRepository.SaveChangesAsync(
            secondPlan,
            CancellationToken.None);

        Assert.True(result.IsConflict);
    }

    [Fact]
    public async Task Paid_on_is_saved_as_utc()
    {
        var paidOn = new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.FromHours(2));

        var plan = CreatePlan(Guid.NewGuid(), Guid.NewGuid());
        Assert.True(plan.RecordPayment(
            1,
            plan.Instalments.First().Amount,
            paidOn,
            "utc-reference").IsSuccess);

        await using (var dbContext = CreateDbContext())
        {
            var repository = new InstalmentPlanRepository(dbContext);
            repository.Add(plan);
            Assert.True((await repository.SaveChangesAsync(plan, CancellationToken.None)).IsSuccess);
        }

        await using (var dbContext = CreateDbContext())
        {
            var loaded = await dbContext.InstalmentPlans
                .Include(candidate => candidate.Instalments)
                .SingleAsync(candidate => candidate.Id == plan.Id);

            var paidInstalment = loaded.Instalments.Single(instalment => instalment.Number == 1);

            Assert.NotNull(paidInstalment.PaidOn);
            Assert.Equal(TimeSpan.Zero, paidInstalment.PaidOn!.Value.Offset);
            Assert.Equal(paidOn.UtcDateTime, paidInstalment.PaidOn.Value.UtcDateTime);
        }
    }

    [Fact]
    public async Task Payment_adds_one_outbox_event_and_clears_domain_events()
    {
        var plan = CreatePlan(Guid.NewGuid(), Guid.NewGuid());
        Assert.True(plan.RecordPayment(
            1,
            plan.Instalments.First().Amount,
            UtcNow,
            "outbox-reference").IsSuccess);

        Assert.Single(plan.DomainEvents);

        await using (var dbContext = CreateDbContext())
        {
            var repository = new InstalmentPlanRepository(dbContext);
            repository.Add(plan);
            Assert.True((await repository.SaveChangesAsync(plan, CancellationToken.None)).IsSuccess);
        }

        Assert.Empty(plan.DomainEvents);

        await using (var dbContext = CreateDbContext())
        {
            var messages = await dbContext.OutboxMessages
                .Where(message => message.Type == typeof(PaymentSucceededIntegrationEvent).FullName)
                .ToListAsync();

            var matched = messages
                .Select(message => new
                {
                    Message = message,
                    Event = JsonSerializer.Deserialize<PaymentSucceededIntegrationEvent>(
                        message.Content)
                })
                .Where(item => item.Event?.PlanId == plan.Id)
                .ToList();

            var item = Assert.Single(matched);
            var integrationEvent = item.Event!;

            Assert.Equal(typeof(PaymentSucceededIntegrationEvent).FullName, item.Message.Type);
            Assert.Equal(plan.Id, integrationEvent.PlanId);
            Assert.Equal(1, integrationEvent.InstalmentNumber);
            Assert.Equal(500.00m, integrationEvent.Amount);
            Assert.Equal("NGN", integrationEvent.Currency);
            Assert.Equal("outbox-reference", integrationEvent.ProviderReference);
            Assert.Equal(TimeSpan.Zero, item.Message.OccuredAtUtc.Offset);
        }
    }

    [Fact]
    public async Task Payment_outbox_row_is_marked_processed_by_the_processor()
    {
        var plan = CreatePlan(Guid.NewGuid(), Guid.NewGuid());
        Assert.True(plan.RecordPayment(
            1,
            plan.Instalments.First().Amount,
            UtcNow,
            "outbox-process-reference").IsSuccess);

        await using (var dbContext = CreateDbContext())
        {
            var repository = new InstalmentPlanRepository(dbContext);
            repository.Add(plan);
            Assert.True((await repository.SaveChangesAsync(plan, CancellationToken.None)).IsSuccess);
        }

        await factory.ProcessOutboxAsync();

        await using var checkContext = CreateDbContext();
        var messages = await checkContext.OutboxMessages
            .Where(message => message.Type == typeof(PaymentSucceededIntegrationEvent).FullName)
            .ToListAsync();

        var matched = messages
            .Select(message => new
            {
                Message = message,
                Event = JsonSerializer.Deserialize<PaymentSucceededIntegrationEvent>(message.Content)
            })
            .Where(item => item.Event?.PlanId == plan.Id)
            .ToList();

        var item = Assert.Single(matched);
        Assert.NotNull(item.Message.ProcessedOnUtc);
        Assert.Equal(0, item.Message.RetryCount);
        Assert.Null(item.Message.Error);
    }

    [Fact]
    public async Task Read_queries_return_only_the_students_plans()
    {
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        var otherStudentId = Guid.NewGuid();

        await using (var dbContext = CreateDbContext())
        {
            dbContext.InstalmentPlans.Add(CreatePlan(studentId, courseId));
            dbContext.InstalmentPlans.Add(CreatePlan(otherStudentId, Guid.NewGuid()));
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = CreateDbContext())
        {
            var queries = new InstalmentReadQueries(dbContext);

            var plans = await queries.GetForStudentAsync(studentId, CancellationToken.None);

            var plan = Assert.Single(plans);

            Assert.Equal(courseId, plan.CourseId);
            Assert.Equal(1000.00m, plan.TotalAmount);
            Assert.Equal("NGN", plan.Currency);
            Assert.Equal("Active", plan.Status);
            Assert.Equal(2, plan.Instalments.Count);
            Assert.All(
                plan.Instalments,
                instalment => Assert.Equal("Pending", instalment.Status));
        }
    }

    [Fact]
    public async Task Processor_skips_dead_rows_and_processes_the_good_row_behind_them()
    {
        var listener = factory.PaymentListener;
        listener.Clear();

        var deadReferences = new List<string>();

        await using (var dbContext = CreateDbContext())
        {
            for (var i = 0; i < 21; i++)
            {
                var reference = $"dead-{Guid.NewGuid():N}";
                deadReferences.Add(reference);
                dbContext.OutboxMessages.Add(CreateDeadRow(reference, UtcNow.AddMinutes(-10)));
            }

            dbContext.OutboxMessages.Add(CreateOutboxRow("good-after-dead", UtcNow));

            await dbContext.SaveChangesAsync();
        }

        await factory.ProcessOutboxAsync();

        Assert.Equal(1, listener.CountFor("good-after-dead"));

        await using var checkContext = CreateDbContext();
        var rows = await checkContext.OutboxMessages
            .Where(message => message.Content.Contains("dead-") || message.Content.Contains("good-after-dead"))
            .ToListAsync();

        Assert.Equal(22, rows.Count);
        Assert.All(rows.Where(row => row.Content.Contains("dead-")), row =>
        {
            Assert.Null(row.ProcessedOnUtc);
            Assert.True(row.RetryCount >= OutboxProcessor.MaxRetries);
        });
        Assert.NotNull(rows.Single(row => row.Content.Contains("good-after-dead")).ProcessedOnUtc);
    }

    [Fact]
    public async Task Two_processors_at_the_same_time_dispatch_each_row_exactly_once()
    {
        var listener = factory.PaymentListener;
        listener.Clear();
        listener.DelayMs = 150;
        var references = new List<string>();

        try
        {
            await using (var dbContext = CreateDbContext())
            {
                for (var i = 0; i < 10; i++)
                {
                    var reference = $"concurrent-{i}-{Guid.NewGuid():N}";
                    references.Add(reference);
                    dbContext.OutboxMessages.Add(CreateOutboxRow(reference, UtcNow.AddMinutes(i)));
                }

                await dbContext.SaveChangesAsync();
            }

            using var scope1 = factory.Services.CreateScope();
            using var scope2 = factory.Services.CreateScope();

            var processor1 = scope1.ServiceProvider.GetServices<IOutboxProcessor>()
                .OfType<OutboxProcessor>().Single();
            var processor2 = scope2.ServiceProvider.GetServices<IOutboxProcessor>()
                .OfType<OutboxProcessor>().Single();

            await Task.WhenAll(
                processor1.ProcessAsync(CancellationToken.None),
                processor2.ProcessAsync(CancellationToken.None));
        }
        finally
        {
            listener.DelayMs = 0;
        }

        Assert.All(references, reference => Assert.Equal(1, listener.CountFor(reference)));

        await using var checkContext = CreateDbContext();
        var rows = await checkContext.OutboxMessages
            .Where(message => message.Content.Contains("concurrent-"))
            .ToListAsync();

        Assert.Equal(10, rows.Count);
        Assert.All(rows, row => Assert.NotNull(row.ProcessedOnUtc));
    }

    private static OutboxMessage CreateOutboxRow(string providerReference, DateTimeOffset occuredAtUtc)
    {
        var integrationEvent = new PaymentSucceededIntegrationEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100m,
            "NGN",
            providerReference,
            occuredAtUtc);

        return OutboxMessage.Create(
            typeof(PaymentSucceededIntegrationEvent).FullName!,
            JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
            occuredAtUtc);
    }

    private static OutboxMessage CreateDeadRow(string providerReference, DateTimeOffset occuredAtUtc)
    {
        var row = CreateOutboxRow(providerReference, occuredAtUtc);

        for (var attempt = 0; attempt < OutboxProcessor.MaxRetries; attempt++)
            row.MarkAsFailed("dead test row", occuredAtUtc);

        return row;
    }

    [Fact]
    public async Task Overdue_job_marks_late_plans_and_repairs_wrong_status_then_second_run_changes_nothing()
    {
        var today = WestAfricaTime.Today(TimeProvider.System);
        var now = DateTimeOffset.UtcNow;

        var latePlan = CreatePlanWithDueDate(today.AddDays(-1));
        var dueTodayPlan = CreatePlanWithDueDate(today);
        var completedPlan = CreatePlanWithDueDate(today.AddDays(-1));
        Assert.True(completedPlan.RecordPayment(
            1, completedPlan.Instalments.First().Amount, now, $"done-1-{Guid.NewGuid():N}").IsSuccess);
        Assert.True(completedPlan.RecordPayment(
            2, completedPlan.Instalments.Last().Amount, now, $"done-2-{Guid.NewGuid():N}").IsSuccess);

        // Wrong state: instalment 1 paid, instalment 2 Overdue, plan still Active.
        var wrongStatePlan = CreatePlanWithDueDate(today);
        Assert.True(wrongStatePlan.RecordPayment(
            1, wrongStatePlan.Instalments.First().Amount, now, $"wrong-{Guid.NewGuid():N}").IsSuccess);
        wrongStatePlan.Instalments.Last().MarkOverdue();
        Assert.Equal(InstalmentPlanStatus.Active, wrongStatePlan.Status);

        await using (var dbContext = CreateDbContext())
        {
            var repository = new InstalmentPlanRepository(dbContext);
            foreach (var plan in new[] { latePlan, dueTodayPlan, completedPlan, wrongStatePlan })
            {
                repository.Add(plan);
                Assert.True((await repository.SaveChangesAsync(plan, CancellationToken.None)).IsSuccess);
            }
        }

        async Task RunProcessorAsync()
        {
            using var scope = factory.Services.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IOverdueInstalmentProcessor>();
            await processor.ProcessAsync(CancellationToken.None);
        }

        async Task<Dictionary<Guid, (InstalmentPlanStatus Status, uint[] Versions)>> LoadStateAsync()
        {
            await using var checkContext = CreateDbContext();
            var plans = await checkContext.InstalmentPlans
                .Include(plan => plan.Instalments)
                .Where(plan => new[] { latePlan.Id, dueTodayPlan.Id, completedPlan.Id, wrongStatePlan.Id }
                    .Contains(plan.Id))
                .ToListAsync();

            return plans.ToDictionary(
                plan => plan.Id,
                plan => (plan.Status, plan.Instalments.OrderBy(i => i.Number).Select(i => i.Version).ToArray()));
        }

        await RunProcessorAsync();

        var afterFirst = await LoadStateAsync();
        Assert.Equal(InstalmentPlanStatus.Overdue, afterFirst[latePlan.Id].Status);
        Assert.Equal(InstalmentPlanStatus.Active, afterFirst[dueTodayPlan.Id].Status);
        Assert.Equal(InstalmentPlanStatus.Completed, afterFirst[completedPlan.Id].Status);
        Assert.Equal(InstalmentPlanStatus.Overdue, afterFirst[wrongStatePlan.Id].Status);

        await RunProcessorAsync();

        var afterSecond = await LoadStateAsync();
        Assert.Equal(afterFirst.Keys.OrderBy(id => id), afterSecond.Keys.OrderBy(id => id));
        foreach (var (planId, state) in afterFirst)
        {
            Assert.Equal(state.Status, afterSecond[planId].Status);
            Assert.Equal(state.Versions, afterSecond[planId].Versions);
        }
    }

    private static InstalmentPlan CreatePlanWithDueDate(DateOnly firstDueDate) =>
        InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(1000m, "NGN"),
            2,
            firstDueDate,
            DateTimeOffset.UtcNow).Value;

    private PaymentsDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseNpgsql(factory.ConnectionString)
            .Options);

    private static InstalmentPlan CreatePlan(Guid studentId, Guid courseId) =>
        InstalmentPlan.Create(
            studentId,
            courseId,
            Money.Create(1000m, "NGN"),
            2,
            new DateOnly(2026, 1, 1),
            UtcNow).Value;
}
