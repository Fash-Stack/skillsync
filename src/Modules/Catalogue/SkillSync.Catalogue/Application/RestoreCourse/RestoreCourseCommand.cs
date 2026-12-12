using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.RestoreCourse;

internal sealed record RestoreCourseCommand(Guid CourseId, Guid InstructorId) : ICommand;
