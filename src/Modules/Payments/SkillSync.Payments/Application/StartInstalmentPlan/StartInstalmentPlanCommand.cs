using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Application.StartInstalmentPlan;

internal sealed record StartInstalmentPlanCommand(
    Guid StudentId,
    string Email,
    Guid CourseId,
    int Parts,
    DateOnly FirstDueDate) : ICommand<StartInstalmentPlanResponse>;
