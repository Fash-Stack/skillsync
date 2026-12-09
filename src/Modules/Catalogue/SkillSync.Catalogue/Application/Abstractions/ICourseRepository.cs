using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal interface ICourseRepository
{
    Task<Course?> GetAsync(Guid courseId, CancellationToken cancellationToken);

    Task<Course?> GetByVideoAssetIdAsync(Guid assetId, CancellationToken cancellationToken);

    void Add(Course course);

    void Remove(Course course);

    Task<Result> SaveChangesAsync(Course course, CancellationToken cancellationToken);
}
