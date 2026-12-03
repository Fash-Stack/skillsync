using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Contracts.Events;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Domain.Events;
using SkillSync.Catalogue.Infrastructure.Outbox;

using SkillSync.SharedKernel.Domain;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Infrastructure.Persistence;

internal sealed class CourseRepository(CatalogueDbContext dbContext) : ICourseRepository
{
    public Task<Course?> GetAsync(Guid courseId, CancellationToken cancellationToken) =>
        dbContext.Courses
            .Include(course => course.Sections)
                .ThenInclude(section => section.Lessons)
            .FirstOrDefaultAsync(course => course.Id == courseId, cancellationToken);

    public void Add(Course course) => dbContext.Courses.Add(course);

    public void Remove(Course course) => dbContext.Courses.Remove(course);

    public async Task SaveChangesAsync(Course course, CancellationToken cancellationToken)
    {
        EnqueueIntegrationEvents(course);

        await dbContext.SaveChangesAsync(cancellationToken);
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

                CourseUnpublishedDomainEvent unpublished =>
                    new CourseUnpublishedIntegrationEvent(
                        unpublished.CourseId,
                        occuredAtUtc),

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
