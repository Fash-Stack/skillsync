using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.CreateCourse;

internal sealed record CreateCourseCommand(
    Guid InstructorId,
    string Title,
    long Price,
    string Currency,
    string Level,
    string Language) : ICommand<CreateCourseResponse>;

internal sealed record CreateCourseResponse(Guid CourseId);
