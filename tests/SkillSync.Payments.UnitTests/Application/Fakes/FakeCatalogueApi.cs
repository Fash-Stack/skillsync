using SkillSync.Catalogue.Contracts;

namespace SkillSync.Payments.UnitTests.Application.Fakes;

internal sealed class FakeCatalogueApi : ICatalogueApi
{
    private readonly Dictionary<Guid, CourseSummary> _courses = [];

    public void Add(CourseSummary course) => _courses[course.Id] = course;

    public Task<CourseSummary?> GetCourseByIdAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        Task.FromResult(_courses.GetValueOrDefault(courseId));
}
