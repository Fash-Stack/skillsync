namespace SkillSync.Catalogue.Application.Abstractions;

internal interface IVideoReconciliationProcessor
{
    Task ProcessAsync(CancellationToken cancellationToken);
}
