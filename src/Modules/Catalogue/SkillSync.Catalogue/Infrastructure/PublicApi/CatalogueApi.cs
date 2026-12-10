using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Contracts;
using SkillSync.Catalogue.Infrastructure.Persistence;

namespace SkillSync.Catalogue.Infrastructure.PublicApi;

internal sealed class CatalogueApi(CatalogueDbContext dbContext)
    : ICatalogueApi
{
    public async Task<CourseSummary?> GetCourseByIdAsync(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        var course = await dbContext.Courses
            .AsNoTracking()
            .Where(course => course.Id == courseId)
            .Select(course => new
            {
                course.Id,
                course.Title,
                course.Price,
                course.Currency,
                course.InstructorId,
                course.Status
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (course is null)
            return null;

        return new CourseSummary(
            course.Id,
            course.Title,
            course.Price,
            course.Currency,
            course.InstructorId,
            course.Status.ToString());
    }
}
