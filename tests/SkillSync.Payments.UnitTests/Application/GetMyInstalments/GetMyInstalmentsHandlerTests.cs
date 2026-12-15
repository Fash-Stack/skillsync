using SkillSync.Payments.Application.GetMyInstalments;
using SkillSync.Payments.UnitTests.Application.Fakes;

namespace SkillSync.Payments.UnitTests.Application.GetMyInstalments;

public class GetMyInstalmentsHandlerTests
{
    [Fact]
    public async Task Returns_only_the_current_students_plans()
    {
        var queries = new FakeInstalmentReadQueries();
        var studentId = Guid.NewGuid();

        queries.Plans.Add(new InstalmentPlanSummary(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100m,
            "NGN",
            "Active",
            [new InstalmentSummary(
                1,
                50m,
                "NGN",
                new DateOnly(2026, 2, 1),
                "Pending",
                null)]));

        var result = await new GetMyInstalmentsHandler(queries).Handle(
            new GetMyInstalmentsQuery(studentId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(studentId, queries.RequestedStudentId);
        Assert.Single(result.Value.Plans);
    }

    [Fact]
    public async Task Returns_an_empty_list_when_there_are_no_plans()
    {
        var queries = new FakeInstalmentReadQueries();

        var result = await new GetMyInstalmentsHandler(queries).Handle(
            new GetMyInstalmentsQuery(Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Plans);
    }
}
