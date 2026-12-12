using Microsoft.EntityFrameworkCore;

using Npgsql;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;

namespace SkillSync.Payments.Infrastructure.Persistence;

internal sealed class PaymentNeedsReviewRepository(PaymentsDbContext dbContext)
    : IPaymentNeedsReviewRepository
{
    public async Task<SaveChangesResult> StoreAsync(
        PaymentNeedsReview review,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(review);

        dbContext.PaymentNeedsReviews.Add(review);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return new SaveChangesResult(SaveOutcome.Saved);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            dbContext.Entry(review).State = EntityState.Detached;

            return new SaveChangesResult(SaveOutcome.Saved);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.Entry(review).State = EntityState.Detached;

            return new SaveChangesResult(SaveOutcome.Conflict);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is NpgsqlException { IsTransient: true })
        {
            return new SaveChangesResult(SaveOutcome.TemporaryError);
        }
        catch (NpgsqlException exception) when (exception.IsTransient)
        {
            return new SaveChangesResult(SaveOutcome.TemporaryError);
        }
        catch (Exception)
        {
            return new SaveChangesResult(SaveOutcome.Failed);
        }
    }
}
