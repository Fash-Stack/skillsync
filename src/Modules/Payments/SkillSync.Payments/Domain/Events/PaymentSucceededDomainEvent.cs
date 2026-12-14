using SkillSync.SharedKernel.Domain;

namespace SkillSync.Payments.Domain.Events;

internal sealed record PaymentSucceededDomainEvent(
    Guid Id,
    Guid PlanId,
    Guid StudentId,
    Guid CourseId,
    int InstalmentNumber,
    decimal Amount,
    string Currency,
    string ProviderReference,
    DateTime OccuredOnUtc) : IDomainEvent;
