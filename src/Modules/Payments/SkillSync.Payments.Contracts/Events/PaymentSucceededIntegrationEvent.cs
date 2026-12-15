using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Contracts.Events;

public sealed record PaymentSucceededIntegrationEvent(
    Guid PlanId,
    Guid StudentId,
    Guid CourseId,
    int InstalmentNumber,
    decimal Amount,
    string Currency,
    string ProviderReference,
    DateTimeOffset OccuredOnUtc) : IIntegrationEvent;
