using System.Data.Common;
using System.Linq.Expressions;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Contracts.Events;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Domain.Events;
using SkillSync.Catalogue.Infrastructure.Outbox;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Persistence;

internal sealed class CourseRepository(CatalogueDbContext dbContext) : ICourseRepository
{
    private readonly HashSet<Guid> _persistedSectionIds = [];
    private readonly HashSet<Guid> _persistedLessonIds = [];

    public async Task<Course?> GetAsync(Guid courseId, CancellationToken cancellationToken)
    {
        var course = await dbContext.Courses
            .Include(course => course.Sections)
                .ThenInclude(section => section.Lessons)
            .FirstOrDefaultAsync(course => course.Id == courseId, cancellationToken);

        if (course is not null)
        {
            RememberPersistedChildren(course);
        }

        return course;
    }

    public Task<Course?> GetByVideoLessonAsync(Guid lessonId, CancellationToken cancellationToken) =>
        GetByVideoLessonAsync(
            course => course.Sections.Any(section =>
                section.Lessons.Any(lesson => lesson.Id == lessonId)),
            cancellationToken);

    public Task<Course?> GetByVideoAssetIdAsync(string assetId, CancellationToken cancellationToken) =>
        GetByVideoLessonAsync(
            course => course.Sections.Any(section =>
                section.Lessons.Any(lesson => lesson.VideoAssetId == assetId)),
            cancellationToken);

    public Task<Course?> GetByVideoUploadIdAsync(string uploadId, CancellationToken cancellationToken) =>
        GetByVideoLessonAsync(
            course => course.Sections.Any(section =>
                section.Lessons.Any(lesson => lesson.VideoUploadId == uploadId)),
            cancellationToken);

    private async Task<Course?> GetByVideoLessonAsync(
        Expression<Func<Course, bool>> predicate,
        CancellationToken cancellationToken)
    {
        try
        {
            var course = await dbContext.Courses
                .Include(course => course.Sections)
                    .ThenInclude(section => section.Lessons)
                .FirstOrDefaultAsync(predicate, cancellationToken);

            if (course is not null)
            {
                RememberPersistedChildren(course);
            }

            return course;
        }
        catch (DbException exception)
        {
            throw new TemporaryVideoStoreException(exception);
        }
    }

    public void Add(Course course) => dbContext.Courses.Add(course);

    public void Remove(Course course) => dbContext.Courses.Remove(course);

    public async Task<Result> SaveChangesAsync(Course course, CancellationToken cancellationToken)
    {
        EnqueueIntegrationEvents(course);
        MarkNewChildrenAsAdded(course);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(CatalogueErrors.ConcurrencyConflict);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(CatalogueErrors.TemporaryWebhookFailure);
        }
    }

    private void RememberPersistedChildren(Course course)
    {
        foreach (var section in course.Sections)
        {
            _persistedSectionIds.Add(section.Id);

            foreach (var lesson in section.Lessons)
            {
                _persistedLessonIds.Add(lesson.Id);
            }
        }
    }

    private void MarkNewChildrenAsAdded(Course course)
    {
        foreach (var section in course.Sections)
        {
            if (!_persistedSectionIds.Contains(section.Id))
            {
                dbContext.Set<Section>().Add(section);
            }

            foreach (var lesson in section.Lessons)
            {
                if (!_persistedLessonIds.Contains(lesson.Id))
                {
                    dbContext.Set<Lesson>().Add(lesson);
                }
            }
        }
    }

    private void EnqueueIntegrationEvents(Course course)
    {
        foreach (var domainEvent in course.DomainEvents)
        {
            var occuredAtUtc = new DateTimeOffset(domainEvent.OccuredOnUtc, TimeSpan.Zero);

            var integrationEvent = domainEvent switch
            {
                CoursePublishedDomainEvent published =>
                    new CoursePublishedIntegrationEvent(
                        published.CourseId,
                        published.InstructorId,
                        occuredAtUtc) as IIntegrationEvent,

                CourseArchivedDomainEvent archived =>
                    new CourseArchivedIntegrationEvent(
                        archived.CourseId,
                        archived.InstructorId,
                        occuredAtUtc) as IIntegrationEvent,

                _ => throw new InvalidOperationException(
                    $"Unsupported domain event type: {domainEvent.GetType().Name}")
            };

            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                integrationEvent.GetType().FullName!,
                JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
                occuredAtUtc));
        }

        course.ClearDomainEvents();
    }
}
