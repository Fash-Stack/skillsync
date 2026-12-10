namespace SkillSync.Catalogue.Contracts;

public sealed record CourseSummary(
    Guid Id,
    string Title,
    long Price,
    string Currency,
    Guid InstructorId,
    string Status);
