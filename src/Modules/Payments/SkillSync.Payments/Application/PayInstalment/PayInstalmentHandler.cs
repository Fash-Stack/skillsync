using Microsoft.Extensions.Options;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.Common;
using SkillSync.Payments.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.PayInstalment;

internal sealed class PayInstalmentHandler(
    IInstalmentPlanRepository repository,
    IPaymentGateway paymentGateway,
    IOptions<PaymentsOptions> options)
    : ICommandHandler<PayInstalmentCommand, PayInstalmentResponse>
{
    public async Task<Result<PayInstalmentResponse>> Handle(
        PayInstalmentCommand command,
        CancellationToken cancellationToken)
    {
        var plan = await repository.GetAsync(command.PlanId, cancellationToken);

        if (plan is null || plan.StudentId != command.StudentId)
        {
            return Result.Failure<PayInstalmentResponse>(
                PaymentsApplicationErrors.PlanNotFound);
        }

        if (!options.Value.SupportsCurrency(plan.TotalPrice.Currency))
        {
            return Result.Failure<PayInstalmentResponse>(
                PaymentsApplicationErrors.UnsupportedCurrency);
        }

        var instalment = plan.Instalments
            .FirstOrDefault(candidate => candidate.Number == command.InstalmentNumber);

        if (instalment is null)
        {
            return Result.Failure<PayInstalmentResponse>(
                PaymentsApplicationErrors.InstalmentNotFound);
        }

        var nextUnpaid = plan.Instalments
            .Where(candidate => candidate.Status != InstalmentStatus.Paid)
            .OrderBy(candidate => candidate.Number)
            .FirstOrDefault();

        if (nextUnpaid is null)
        {
            return Result.Failure<PayInstalmentResponse>(
                PaymentsErrors.PlanCompleted);
        }

        if (nextUnpaid.Number != instalment.Number)
        {
            return Result.Failure<PayInstalmentResponse>(
                PaymentsApplicationErrors.InstalmentNotPayable);
        }

        var reference = PaymentReference.For(plan.Id, instalment.Number);

        var linkResult = await paymentGateway.CreatePaymentLinkAsync(
            new PaymentLinkRequest(
                plan.Id,
                plan.StudentId,
                instalment.Number,
                instalment.Amount,
                command.Email,
                reference),
            cancellationToken);

        if (linkResult.IsFailure)
        {
            return Result.Failure<PayInstalmentResponse>(linkResult.Error);
        }

        return Result.Success(new PayInstalmentResponse(
            plan.Id,
            instalment.Number,
            instalment.Amount,
            linkResult.Value.Url,
            linkResult.Value.Reference));
    }
}
