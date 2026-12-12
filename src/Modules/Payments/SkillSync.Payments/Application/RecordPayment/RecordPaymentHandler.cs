using Microsoft.Extensions.Logging;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.RecordPayment;

internal sealed class RecordPaymentHandler(
    IInstalmentPlanRepository repository,
    IPaymentNeedsReviewRepository reviewRepository,
    TimeProvider timeProvider,
    ILogger<RecordPaymentHandler> logger)
    : ICommandHandler<RecordPaymentCommand>
{
    private static readonly Action<ILogger, string, Guid, int, string, Exception?> NeedsReview = LoggerMessage.Define<string, Guid, int, string>(
        LogLevel.Error,
        new EventId(1, "PaymentNeedsReview"),
        "Payment needs review for reference {Reference} on plan {PlanId} instalment {InstalmentNumber}: {Reason}.");

    public async Task<Result> Handle(
        RecordPaymentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var plan = await repository.GetAsync(command.PlanId, cancellationToken);

        if (plan is null)
        {
            return await StoreReviewAsync(
                PaymentsApplicationErrors.PlanNotFound,
                command,
                cancellationToken);
        }

        if (command.ChargedAmount < command.Amount)
        {
            return await StoreReviewAsync(
                PaymentsErrors.PaymentAmountMismatch,
                command,
                cancellationToken);
        }

        if (!Money.IsValidCurrency(command.Currency))
        {
            return await StoreReviewAsync(
                PaymentsErrors.CurrencyMismatch,
                command,
                cancellationToken);
        }

        var paymentResult = plan.RecordPayment(
            command.InstalmentNumber,
            Money.Create(command.Amount, command.Currency),
            timeProvider.GetUtcNow(),
            command.ProviderReference);

        if (paymentResult.IsFailure)
        {
            if (paymentResult.Error == PaymentsErrors.DuplicateReference)
            {
                return Result.Success();
            }

            if (IsReviewError(paymentResult.Error))
            {
                return await StoreReviewAsync(
                    paymentResult.Error,
                    command,
                    cancellationToken);
            }

            return paymentResult;
        }

        return (await repository.SaveChangesAsync(plan, cancellationToken)).ToResult();
    }

    private static bool IsReviewError(DomainError error) =>
        error == PaymentsErrors.PlanCompleted ||
        error == PaymentsErrors.InstalmentAlreadyPaid ||
        error == PaymentsErrors.InstalmentNotFound ||
        error == PaymentsErrors.PaymentOutOfOrder ||
        error == PaymentsErrors.CurrencyMismatch ||
        error == PaymentsErrors.PaymentAmountMismatch;

    private async Task<Result> StoreReviewAsync(
        DomainError error,
        RecordPaymentCommand command,
        CancellationToken cancellationToken)
    {
        var currency = command.Currency ?? string.Empty;

        if (currency.Length > 10)
        {
            currency = currency[..10];
        }

        var review = PaymentNeedsReview.Create(
            command.PlanId,
            command.InstalmentNumber,
            command.ChargedAmount,
            currency,
            command.ProviderReference,
            error.Code,
            timeProvider.GetUtcNow());

        NeedsReview(
            logger,
            command.ProviderReference,
            command.PlanId,
            command.InstalmentNumber,
            error.Code,
            null);

        var stored = await reviewRepository.StoreAsync(review, cancellationToken);

        return stored.ToResult();
    }
}
