using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.UpdateCourseDetails;

internal sealed record UpdateCourseDetailsCommand(
    Guid CourseId,
    Guid InstructorId,
    string Title,
    string? ShortDescription,
    long Price,
    string Currency,
    string Level,
    string Language) : ICommand;
