using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application;

internal static class PaymentsApplicationErrors
{
    public static readonly DomainError CourseNotFound = DomainError.NotFound(
        "Payments.CourseNotFound",
        "The requested course could not be found.");

    public static readonly DomainError UnfinishedPlanAlreadyPaid = DomainError.Conflict(
        "Payments.UnfinishedPlanAlreadyPaid",
        "An instalment plan for this course already has a paid instalment.");

    public static readonly DomainError PlanNotFound = DomainError.NotFound(
        "Payments.PlanNotFound",
        "The requested instalment plan could not be found.");

    public static readonly DomainError InvalidCourseId = DomainError.Validation(
        "Payments.InvalidCourseId",
        "A valid course id is required.");

    public static readonly DomainError InvalidEmail = DomainError.Validation(
        "Payments.InvalidEmail",
        "A valid email address is required.");

    public static readonly DomainError InvalidPartsRange = DomainError.Validation(
        "Payments.InvalidPartsRange",
        "The number of parts must be between 2 and 12.");

    public static readonly DomainError InvalidDueDate = DomainError.Validation(
        "Payments.InvalidDueDate",
        "The first due date must be from today up to 30 days ahead.");

    public static readonly DomainError InvalidPlanId = DomainError.Validation(
        "Payments.InvalidPlanId",
        "A valid plan id is required.");

    public static readonly DomainError InvalidAmount = DomainError.Validation(
        "Payments.InvalidAmount",
        "The payment amount must be greater than zero.");

    public static readonly DomainError InvalidCurrency = DomainError.Validation(
        "Payments.InvalidCurrency",
        "The currency must be a three-letter ISO 4217 code.");

    public static readonly DomainError UnsupportedCurrency = DomainError.Validation(
        "Payments.UnsupportedCurrency",
        "This currency is not supported for payments.");

    public static readonly DomainError InvalidReference = DomainError.Validation(
        "Payments.InvalidReference",
        "A provider reference is required.");

    public static readonly DomainError MissingSubject = DomainError.Unauthorized(
        "Payments.MissingSubject",
        "The authenticated user has no subject identifier.");

    public static readonly DomainError UserNotFound = DomainError.Unauthorized(
        "Payments.UserNotFound",
        "The authenticated user could not be found.");

    public static readonly DomainError InvalidInstalmentNumber = DomainError.Validation(
        "Payments.InvalidInstalmentNumber",
        "A valid instalment number is required.");

    public static readonly DomainError InstalmentNotFound = DomainError.NotFound(
        "Payments.InstalmentNotFound",
        "The requested instalment could not be found in this plan.");

    public static readonly DomainError InstalmentNotPayable = DomainError.Conflict(
        "Payments.InstalmentNotPayable",
        "Only the next unpaid instalment can be paid.");

    public static readonly DomainError PaymentGatewayFailed = DomainError.BadGateway(
        "Payments.PaymentGatewayFailed",
        "The payment provider is unavailable. Please retry later.");

    public static readonly DomainError SaveConflict = DomainError.Conflict(
        "Payments.SaveConflict",
        "The plan was changed by someone else. Reload it and try again.");

    public static readonly DomainError TemporaryError = DomainError.Problem(
        "Payments.TemporaryError",
        "A temporary error occurred. Please retry.");

    public static readonly DomainError SaveFailed = DomainError.Failure(
        "Payments.SaveFailed",
        "The plan could not be saved.");
}
