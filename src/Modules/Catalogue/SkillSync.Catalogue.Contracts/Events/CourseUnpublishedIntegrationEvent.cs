using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Contracts.Events;

public sealed record CourseUnpublishedIntegrationEvent(
    Guid CourseId,
    DateTimeOffset OccuredOnUtc) : IIntegrationEvent;
