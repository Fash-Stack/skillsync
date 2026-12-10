using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Contracts.Events;

public sealed record CoursePublishedIntegrationEvent(
    Guid CourseId,
    Guid InstructorId,
    DateTimeOffset OccuredOnUtc) : IIntegrationEvent;
