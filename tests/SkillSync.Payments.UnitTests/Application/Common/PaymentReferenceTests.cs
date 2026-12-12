using SkillSync.Payments.Application.Common;

namespace SkillSync.Payments.UnitTests.Application.Common;

public class PaymentReferenceTests
{
    [Fact]
    public void Two_attempts_produce_different_references()
    {
        var planId = Guid.NewGuid();

        var first = PaymentReference.For(planId, 1);
        var second = PaymentReference.For(planId, 1);

        Assert.NotEqual(first, second);
        Assert.StartsWith($"PAY-{planId:N}-1-", first);
        Assert.StartsWith($"PAY-{planId:N}-1-", second);
    }

    [Fact]
    public void Empty_plan_id_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => PaymentReference.For(Guid.Empty, 1));
    }
}
