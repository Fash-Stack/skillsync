using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.ApproveCourse;

internal sealed record ApproveCourseCommand(Guid CourseId) : ICommand;
