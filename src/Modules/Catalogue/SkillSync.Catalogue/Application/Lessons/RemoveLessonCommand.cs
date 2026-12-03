using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed record RemoveLessonCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    Guid LessonId) : ICommand;
