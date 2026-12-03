using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed record RemoveSectionCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId) : ICommand;
