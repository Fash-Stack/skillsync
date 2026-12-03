using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed record AddSectionCommand(
    Guid CourseId,
    Guid InstructorId,
    string Title,
    int? Position) : ICommand<AddSectionResponse>;
