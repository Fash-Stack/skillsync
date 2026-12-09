using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed record MoveLessonCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    Guid LessonId,
    int NewPosition) : ICommand;
