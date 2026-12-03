using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Persistence;

internal sealed class CourseReadRepository(CatalogueDbContext dbContext)
    : ICourseReadRepository
{
    public async Task<PagedResult<CourseListItemResponse>> ListPublishedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Courses
            .AsNoTracking()
            .Where(course => course.Status == CourseStatus.Published);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(course => course.PublishedAtUtc)
            .ThenBy(course => course.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(course => new CourseListItemResponse(
                course.Id,
                course.InstructorId,
                course.Title,
                course.ShortDescription,
                course.Level,
                course.Language,
                course.Price,
                course.Currency,
                course.PublishedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<CourseListItemResponse>(
            items,
            page,
            pageSize,
            totalCount);
    }
}
