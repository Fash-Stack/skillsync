using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.ReturnCourse;

internal sealed record ReturnCourseCommand(Guid CourseId, string Reason) : ICommand;
