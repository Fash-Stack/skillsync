using SkillSync.SharedKernel.Domain;

namespace SkillSync.Catalogue.Domain.Events;

internal sealed record CourseUnpublishedDomainEvent(
    Guid Id,
    Guid CourseId,
    DateTime OccuredOnUtc) : IDomainEvent;
