using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.Application.Abstractions;

internal interface ICourseRepository
{
    Task<Course?> GetAsync(Guid courseId, CancellationToken cancellationToken);

    void Add(Course course);

    void Remove(Course course);

    Task SaveChangesAsync(Course course, CancellationToken cancellationToken);
}
