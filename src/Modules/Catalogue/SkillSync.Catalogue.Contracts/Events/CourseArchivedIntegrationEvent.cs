using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Contracts.Events;

public sealed record CourseArchivedIntegrationEvent(
    Guid CourseId,
    Guid InstructorId,
    DateTimeOffset OccuredOnUtc) : IIntegrationEvent;
