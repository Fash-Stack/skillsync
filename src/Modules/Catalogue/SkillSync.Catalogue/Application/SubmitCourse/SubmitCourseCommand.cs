using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.SubmitCourse;

internal sealed record SubmitCourseCommand(Guid CourseId, Guid InstructorId) : ICommand;
