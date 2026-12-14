namespace SkillSync.Catalogue.Contracts;

public sealed record CourseSummary(
    Guid Id,
    string Title,
    // Price is in major units (for example 1000 = 1,000.00).
    long Price,
    string Currency,
    Guid InstructorId,
    string Status);
