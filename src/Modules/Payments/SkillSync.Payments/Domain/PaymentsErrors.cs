using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Domain;

internal static class PaymentsErrors
{
    public static readonly DomainError InvalidParts = DomainError.Validation(
        "Payments.InvalidParts",
        "An instalment plan needs at least two parts.");

    public static readonly DomainError InvalidTotalPrice = DomainError.Validation(
        "Payments.InvalidTotalPrice",
        "Every instalment must be greater than zero.");

    public static readonly DomainError CurrencyMismatch = DomainError.Validation(
        "Payments.CurrencyMismatch",
        "The payment currency does not match the plan currency.");

    public static readonly DomainError PaymentAmountMismatch = DomainError.Validation(
        "Payments.PaymentAmountMismatch",
        "The payment amount does not match the next instalment amount.");

    public static readonly DomainError PlanCompleted = DomainError.Conflict(
        "Payments.PlanCompleted",
        "The plan is fully paid and cannot accept another payment.");

    public static readonly DomainError DuplicateReference = DomainError.Conflict(
        "Payments.DuplicateReference",
        "This provider reference has already been used in this plan.");

    public static readonly DomainError InstalmentAlreadyPaid = DomainError.Conflict(
        "Payments.InstalmentAlreadyPaid",
        "This instalment has already been paid.");

    public static readonly DomainError InstalmentNotFound = DomainError.NotFound(
        "Payments.InstalmentNotFound",
        "The instalment could not be found in this plan.");

    public static readonly DomainError PaymentOutOfOrder = DomainError.Conflict(
        "Payments.PaymentOutOfOrder",
        "Only the next unpaid instalment can be paid.");
}
