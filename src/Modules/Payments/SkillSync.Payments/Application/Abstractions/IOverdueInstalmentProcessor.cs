namespace SkillSync.Payments.Application.Abstractions;

internal interface IOverdueInstalmentProcessor
{
    Task ProcessAsync(CancellationToken cancellationToken);
}
