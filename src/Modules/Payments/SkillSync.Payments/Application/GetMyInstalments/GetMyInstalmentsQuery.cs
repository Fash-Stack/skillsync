using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Application.GetMyInstalments;

internal sealed record GetMyInstalmentsQuery(Guid StudentId)
    : IQuery<MyInstalmentsResponse>;
