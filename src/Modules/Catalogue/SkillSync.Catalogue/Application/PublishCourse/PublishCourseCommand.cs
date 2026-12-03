using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.PublishCourse;

internal sealed record PublishCourseCommand(
    Guid CourseId,
    Guid InstructorId) : ICommand;
