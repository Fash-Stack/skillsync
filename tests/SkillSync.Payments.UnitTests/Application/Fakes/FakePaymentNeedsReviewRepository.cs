using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;

namespace SkillSync.Payments.UnitTests.Application.Fakes;

internal sealed class FakePaymentNeedsReviewRepository : IPaymentNeedsReviewRepository
{
    public List<PaymentNeedsReview> Stored { get; } = [];

    public SaveChangesResult Result { get; set; } = new(SaveOutcome.Saved);

    public Task<SaveChangesResult> StoreAsync(
        PaymentNeedsReview review,
        CancellationToken cancellationToken)
    {
        Stored.Add(review);

        return Task.FromResult(Result);
    }
}
