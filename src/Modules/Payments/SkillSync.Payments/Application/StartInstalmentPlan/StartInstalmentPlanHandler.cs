using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Contracts;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.Common;
using SkillSync.Payments.Domain;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.StartInstalmentPlan;

internal sealed class StartInstalmentPlanHandler(
    ICatalogueApi catalogueApi,
    IInstalmentPlanRepository repository,
    IPaymentGateway paymentGateway,
    TimeProvider timeProvider,
    IOptions<PaymentsOptions> options,
    ILogger<StartInstalmentPlanHandler> logger)
    : ICommandHandler<StartInstalmentPlanCommand, StartInstalmentPlanResponse>
{
    private static readonly Action<ILogger, Guid, long, long, Exception?> CoursePriceAboveLimit =
        LoggerMessage.Define<Guid, long, long>(
            LogLevel.Warning,
            new EventId(1, "CoursePriceAboveLimit"),
            "Course {CourseId} has price {Price}, above the configured limit {MaxPrice}.");

    public async Task<Result<StartInstalmentPlanResponse>> Handle(
        StartInstalmentPlanCommand command,
        CancellationToken cancellationToken)
    {
        var course = await catalogueApi.GetCourseByIdAsync(
            command.CourseId,
            cancellationToken);

        if (course is null)
        {
            return Result.Failure<StartInstalmentPlanResponse>(
                PaymentsApplicationErrors.CourseNotFound);
        }

        if (!Money.IsValidCurrency(course.Currency))
        {
            return Result.Failure<StartInstalmentPlanResponse>(
                PaymentsApplicationErrors.InvalidCurrency);
        }

        if (!options.Value.SupportsCurrency(course.Currency))
        {
            return Result.Failure<StartInstalmentPlanResponse>(
                PaymentsApplicationErrors.UnsupportedCurrency);
        }

        var existing = await repository.GetUnfinishedPlanAsync(
            command.StudentId,
            command.CourseId,
            cancellationToken);

        InstalmentPlan plan;
        var isNewPlan = false;

        if (existing is not null)
        {
            if (existing.Instalments.Any(instalment =>
                instalment.Status == InstalmentStatus.Paid))
            {
                return Result.Failure<StartInstalmentPlanResponse>(
                    PaymentsApplicationErrors.UnfinishedPlanAlreadyPaid);
            }

            plan = existing;
        }
        else
        {
            if (course.Price < 0)
            {
                return Result.Failure<StartInstalmentPlanResponse>(
                    PaymentsApplicationErrors.InvalidAmount);
            }

            if (course.Price > options.Value.MaxCoursePrice)
            {
                CoursePriceAboveLimit(
                    logger,
                    course.Id,
                    course.Price,
                    options.Value.MaxCoursePrice,
                    null);

                return Result.Failure<StartInstalmentPlanResponse>(
                    PaymentsApplicationErrors.InvalidAmount);
            }

            var planResult = InstalmentPlan.Create(
                command.StudentId,
                command.CourseId,
                Money.Create(course.Price, course.Currency),
                command.Parts,
                command.FirstDueDate,
                timeProvider.GetUtcNow());

            if (planResult.IsFailure)
            {
                return Result.Failure<StartInstalmentPlanResponse>(planResult.Error);
            }

            plan = planResult.Value;
            repository.Add(plan);
            isNewPlan = true;
        }

        if (isNewPlan)
        {
            var save = (await repository.SaveChangesAsync(plan, cancellationToken)).ToResult();

            if (save.IsFailure)
            {
                return Result.Failure<StartInstalmentPlanResponse>(save.Error);
            }
        }

        var firstInstalment = plan.Instalments
            .OrderBy(instalment => instalment.Number)
            .First();

        var reference = PaymentReference.For(plan.Id, firstInstalment.Number);

        var linkResult = await paymentGateway.CreatePaymentLinkAsync(
            new PaymentLinkRequest(
                plan.Id,
                plan.StudentId,
                firstInstalment.Number,
                firstInstalment.Amount,
                command.Email,
                reference),
            cancellationToken);

        if (linkResult.IsFailure)
        {
            return Result.Failure<StartInstalmentPlanResponse>(linkResult.Error);
        }

        return Result.Success(new StartInstalmentPlanResponse(
            plan.Id,
            linkResult.Value.Url,
            linkResult.Value.Reference,
            ReusedExistingPlan: existing is not null,
            Parts: plan.Instalments.Count,
            FirstInstalmentAmount: firstInstalment.Amount));
    }
}
