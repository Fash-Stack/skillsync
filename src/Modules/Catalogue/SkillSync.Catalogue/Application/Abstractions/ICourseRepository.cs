using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal interface ICourseRepository
{
    Task<Course?> GetAsync(Guid courseId, CancellationToken cancellationToken);

    Task<Course?> GetByVideoLessonAsync(Guid lessonId, CancellationToken cancellationToken);

    Task<Course?> GetByVideoAssetIdAsync(string assetId, CancellationToken cancellationToken);

    Task<Course?> GetByVideoUploadIdAsync(string uploadId, CancellationToken cancellationToken);

    void Add(Course course);

    void Remove(Course course);

    Task<Result> SaveChangesAsync(Course course, CancellationToken cancellationToken);
}
