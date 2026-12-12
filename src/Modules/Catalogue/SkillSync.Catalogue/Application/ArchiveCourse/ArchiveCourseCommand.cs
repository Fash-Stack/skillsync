using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.ArchiveCourse;

internal sealed record ArchiveCourseCommand(Guid CourseId, Guid ActorId, bool ActorIsAdmin) : ICommand;
