using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed record MoveSectionCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    int NewPosition) : ICommand;
