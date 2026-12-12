using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Contracts.Events;

public sealed record EmailConfirmationRequestedIntegrationEvent(Guid UserId) : IIntegrationEvent;
