using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.DeleteCourse;

internal sealed record DeleteCourseCommand(
    Guid CourseId,
    Guid InstructorId) : ICommand;
