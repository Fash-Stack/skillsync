namespace SkillSync.Payments.Application.Common;

internal static class PaymentReference
{
    public static string For(Guid planId, int instalmentNumber)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException(
                "The plan id must not be empty.",
                nameof(planId));
        }

        if (instalmentNumber < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instalmentNumber),
                "The instalment number must be at least one.");
        }

        return $"PAY-{planId:N}-{instalmentNumber}-{Guid.NewGuid():N}";
    }
}
