using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Contracts.Events;

public sealed record UserRegisteredIntegrationEvent(Guid UserId) : IIntegrationEvent;
