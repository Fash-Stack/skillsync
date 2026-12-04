using SkillSync.SharedKernel.Domain;

namespace SkillSync.Catalogue.Domain.Events;

internal sealed record CoursePublishedDomainEvent(
    Guid Id,
    Guid CourseId,
    Guid InstructorId,
    DateTime OccuredOnUtc) : IDomainEvent;
