using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Contracts.Events;

public sealed record PasswordResetRequestedIntegrationEvent(Guid UserId) : IIntegrationEvent;
