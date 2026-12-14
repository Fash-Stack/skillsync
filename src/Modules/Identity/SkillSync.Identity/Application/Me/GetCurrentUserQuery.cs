using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Identity.Application.Me;

internal sealed record GetCurrentUserQuery(Guid UserId) : IQuery<CurrentUserResponse>;
