using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Video;

internal sealed record RequestVideoUploadCommand(
    Guid CourseId,
    Guid LessonId,
    Guid InstructorId) : ICommand<RequestVideoUploadResponse>;
