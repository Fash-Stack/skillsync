namespace SkillSync.Catalogue.Contracts;

public interface ICatalogueApi
{
    Task<CourseSummary?> GetCourseByIdAsync(
        Guid courseId,
        CancellationToken cancellationToken);
}
