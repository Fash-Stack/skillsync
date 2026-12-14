using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;
using SkillSync.Payments.Infrastructure.Overdue;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Infrastructure.Overdue;

public class OverdueInstalmentProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 10);

    [Fact]
    public async Task ProcessAsync_WhenDueYesterday_MarksInstalmentAndPlanOverdue()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(Today.AddDays(-1));
        repository.Seed(plan);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentStatus.Overdue, plan.Instalments.First().Status);
        Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status);
        Assert.Equal(1, repository.SaveAttemptsFor(plan.Id));
    }

    [Fact]
    public async Task ProcessAsync_WhenDueToday_StaysPending()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(Today);
        repository.Seed(plan);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentStatus.Pending, plan.Instalments.First().Status);
        Assert.Equal(InstalmentPlanStatus.Active, plan.Status);
        Assert.Equal(0, repository.SaveAttemptsFor(plan.Id));
    }

    [Fact]
    public async Task ProcessAsync_WhenPlanCompleted_DoesNotChangeIt()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(Today.AddDays(-1));
        PayAll(plan);
        repository.Seed(plan);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentPlanStatus.Completed, plan.Status);
        Assert.All(plan.Instalments, instalment => Assert.Equal(InstalmentStatus.Paid, instalment.Status));
        Assert.Equal(0, repository.SaveAttemptsFor(plan.Id));
    }

    [Fact]
    public async Task ProcessAsync_WhenRunTwice_SecondRunChangesNothing()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(Today.AddDays(-1));
        repository.Seed(plan);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);
        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status);
        Assert.Equal(1, repository.SaveAttemptsFor(plan.Id));
    }

    [Fact]
    public async Task ProcessAsync_At2230Utc_StillSameLagosDaySoDueTodayStaysPending()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(new DateOnly(2026, 6, 1));
        repository.Seed(plan);
        using var harness = CreateProcessor(
            repository, new DateTimeOffset(2026, 6, 1, 22, 30, 0, TimeSpan.Zero));

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentStatus.Pending, plan.Instalments.First().Status);
    }

    [Fact]
    public async Task ProcessAsync_At2330Utc_IsAlreadyNextDayInLagosSoYesterdayWordingApplies()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(new DateOnly(2026, 6, 1));
        repository.Seed(plan);
        using var harness = CreateProcessor(
            repository, new DateTimeOffset(2026, 6, 1, 23, 30, 0, TimeSpan.Zero));

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentStatus.Overdue, plan.Instalments.First().Status);
        Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status);
    }

    [Fact]
    public async Task ProcessAsync_WhenOnePlanConflicts_OthersStillProcessed()
    {
        var repository = new StubRepository();
        var conflicted = CreatePlan(Today.AddDays(-1));
        var good = CreatePlan(Today.AddDays(-1));
        repository.Seed(conflicted);
        repository.Seed(good);
        repository.SaveOutcomeFor(conflicted.Id, SaveOutcome.Conflict);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(1, repository.SaveAttemptsFor(conflicted.Id));
        Assert.Equal(1, repository.SaveAttemptsFor(good.Id));
        Assert.Equal(InstalmentPlanStatus.Overdue, good.Status);
    }

    [Fact]
    public async Task ProcessAsync_AfterMarkingOverdue_InstalmentCanStillBePaid()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(Today.AddDays(-1));
        repository.Seed(plan);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);
        Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status);

        var first = plan.Instalments.First();
        var payment = plan.RecordPayment(1, first.Amount, Now, "pay-after-overdue");

        Assert.True(payment.IsSuccess);
        Assert.Equal(InstalmentStatus.Paid, first.Status);
    }

    [Fact]
    public async Task ProcessAsync_WhenPlanStatusIsWronglyActiveWithOverdueInstalment_FixesStatusOnce()
    {
        var repository = new StubRepository();
        var plan = CreatePlan(Today);
        PayFirst(plan);

        // Wrong state: instalment 2 is Overdue but the plan still says Active
        // (webhook paid #1 while the job marked #2, different rows).
        plan.Instalments.Last().MarkOverdue();
        Assert.Equal(InstalmentPlanStatus.Active, plan.Status);

        repository.Seed(plan);
        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status);
        Assert.Equal(1, repository.SaveAttemptsFor(plan.Id));

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.Equal(1, repository.SaveAttemptsFor(plan.Id));
    }

    [Fact]
    public async Task ProcessAsync_WhenManyLatePlans_WalksBatchesByIdWithoutRepeating()
    {
        var repository = new StubRepository();
        var plans = new List<InstalmentPlan>();

        for (var i = 0; i < 250; i++)
        {
            var plan = CreatePlan(Today.AddDays(-1));
            plans.Add(plan);
            repository.Seed(plan);
        }

        using var harness = CreateProcessor(repository, Now);

        await harness.Processor.ProcessAsync(CancellationToken.None);

        Assert.All(plans, plan => Assert.Equal(InstalmentPlanStatus.Overdue, plan.Status));
        Assert.Equal(3, repository.CandidateCalls.Count);
        Assert.Null(repository.CandidateCalls[0]);
        Assert.Equal(250, plans.Sum(plan => repository.SaveAttemptsFor(plan.Id)));
    }

    private static InstalmentPlan CreatePlan(DateOnly firstDueDate) =>
        InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(1000m, "NGN"),
            2,
            firstDueDate,
            Now).Value;

    private static void PayFirst(InstalmentPlan plan)
    {
        var first = plan.Instalments.First();
        Assert.True(plan.RecordPayment(1, first.Amount, Now, $"pay-{Guid.NewGuid():N}").IsSuccess);
    }

    private static void PayAll(InstalmentPlan plan)
    {
        foreach (var instalment in plan.Instalments.OrderBy(item => item.Number))
        {
            Assert.True(plan.RecordPayment(
                instalment.Number,
                instalment.Amount,
                Now,
                $"pay-{Guid.NewGuid():N}").IsSuccess);
        }
    }

    private static ProcessorHarness CreateProcessor(StubRepository repository, DateTimeOffset now)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IInstalmentPlanRepository>(repository);
        var provider = services.BuildServiceProvider();

        var processor = new OverdueInstalmentProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<OverdueInstalmentProcessor>.Instance,
            new FakeTimeProvider(now));

        return new ProcessorHarness(provider, processor);
    }

    private sealed class ProcessorHarness(
        ServiceProvider provider,
        OverdueInstalmentProcessor processor) : IDisposable
    {
        public OverdueInstalmentProcessor Processor { get; } = processor;

        public void Dispose() => provider.Dispose();
    }

    private sealed class StubRepository : IInstalmentPlanRepository
    {
        private readonly Dictionary<Guid, InstalmentPlan> _plans = [];
        private readonly Dictionary<Guid, SaveOutcome> _saveOutcomes = [];
        private readonly Dictionary<Guid, int> _saveAttempts = [];

        public List<Guid?> CandidateCalls { get; } = [];

        public int SaveAttemptsFor(Guid planId) => _saveAttempts.GetValueOrDefault(planId);

        public void SaveOutcomeFor(Guid planId, SaveOutcome outcome) => _saveOutcomes[planId] = outcome;

        public void Seed(InstalmentPlan plan) => _plans[plan.Id] = plan;

        public void Add(InstalmentPlan plan) => _plans[plan.Id] = plan;

        public Task<InstalmentPlan?> GetAsync(Guid planId, CancellationToken cancellationToken) =>
            Task.FromResult(_plans.GetValueOrDefault(planId));

        public Task<InstalmentPlan?> GetUnfinishedPlanAsync(
            Guid studentId,
            Guid courseId,
            CancellationToken cancellationToken) =>
            Task.FromResult(_plans.Values.FirstOrDefault(plan =>
                plan.StudentId == studentId && plan.CourseId == courseId));

        public Task<SaveChangesResult> SaveChangesAsync(
            InstalmentPlan plan,
            CancellationToken cancellationToken)
        {
            _saveAttempts[plan.Id] = SaveAttemptsFor(plan.Id) + 1;

            var outcome = _saveOutcomes.GetValueOrDefault(plan.Id, SaveOutcome.Saved);

            return Task.FromResult(new SaveChangesResult(outcome));
        }

        public Task<IReadOnlyList<Guid>> GetOverdueCandidateIdsAsync(
            DateOnly today,
            Guid? afterId,
            int batchSize,
            CancellationToken cancellationToken)
        {
            CandidateCalls.Add(afterId);

            IReadOnlyList<Guid> ids = _plans.Values
                .Where(plan =>
                    plan.Status != InstalmentPlanStatus.Completed &&
                    (plan.Instalments.Any(instalment =>
                        instalment.Status == InstalmentStatus.Pending &&
                        instalment.DueDate < today) ||
                     (plan.Status != InstalmentPlanStatus.Overdue &&
                      plan.Instalments.Any(instalment =>
                          instalment.Status == InstalmentStatus.Overdue))) &&
                    (afterId == null || plan.Id.CompareTo(afterId.Value) > 0))
                .OrderBy(plan => plan.Id)
                .Take(batchSize)
                .Select(plan => plan.Id)
                .ToList();

            return Task.FromResult(ids);
        }
    }
}
