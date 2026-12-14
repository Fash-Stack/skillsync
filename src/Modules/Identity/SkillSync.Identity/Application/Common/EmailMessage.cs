namespace SkillSync.Identity.Application.Common;

internal sealed record EmailMessage(string To, string Subject, string Body);
