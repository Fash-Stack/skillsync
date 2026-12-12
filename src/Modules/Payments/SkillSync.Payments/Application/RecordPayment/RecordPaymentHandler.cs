using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.RecordPayment;

internal sealed class RecordPaymentHandler(
    IInstalmentPlanRepository repository,
    TimeProvider timeProvider)
    : ICommandHandler<RecordPaymentCommand>
{
    public async Task<Result> Handle(
        RecordPaymentCommand command,
        CancellationToken cancellationToken)
    {
        var plan = await repository.GetAsync(command.PlanId, cancellationToken);

        if (plan is null)
        {
            return Result.Failure(PaymentsApplicationErrors.PlanNotFound);
        }

        var paymentResult = plan.RecordPayment(
            Money.Create(command.Amount, command.Currency),
            timeProvider.GetUtcNow(),
            command.ProviderReference);

        if (paymentResult.IsFailure)
        {
            if (paymentResult.Error == PaymentsErrors.DuplicateReference)
            {
                return Result.Success();
            }

            return paymentResult;
        }

        return (await repository.SaveChangesAsync(plan, cancellationToken)).ToResult();
    }
}
