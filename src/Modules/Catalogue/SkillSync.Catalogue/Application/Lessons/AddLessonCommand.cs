using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed record AddLessonCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    string Title,
    string Type,
    string ContentLink,
    int DurationMinutes,
    bool FreePreview,
    int? Position) : ICommand<AddLessonResponse>;
