using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Application.Abstractions;

internal interface IPaymentNeedsReviewRepository
{
    Task<SaveChangesResult> StoreAsync(
        PaymentNeedsReview review,
        CancellationToken cancellationToken);
}
