using SkillSync.Payments.Domain;

namespace SkillSync.Payments.UnitTests.Domain;

public class InstalmentPlanStatusTests
{
    [Fact]
    public void Status_values_are_stable_for_the_database_filter()
    {
        Assert.Equal(0, (int)InstalmentPlanStatus.Active);
        Assert.Equal(1, (int)InstalmentPlanStatus.Completed);
        Assert.Equal(2, (int)InstalmentPlanStatus.Overdue);
    }
}
