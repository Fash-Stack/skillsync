using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.UnpublishCourse;

internal sealed record UnpublishCourseCommand(
    Guid CourseId,
    Guid InstructorId) : ICommand;
