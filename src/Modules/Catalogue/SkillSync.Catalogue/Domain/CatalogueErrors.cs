using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Domain;

internal static class CatalogueErrors
{
    public static readonly DomainError MissingSubject = DomainError.Unauthorized(
        "Catalogue.MissingSubject",
        "The request has no valid user identity.");

    public static readonly DomainError NotCourseOwner = DomainError.Unauthorized(
        "Catalogue.NotCourseOwner",
        "Only the course owner can perform this action.");

    public static readonly DomainError CourseNotFound = DomainError.NotFound(
        "Catalogue.CourseNotFound",
        "The requested course could not be found.");

    public static readonly DomainError SectionNotFound = DomainError.NotFound(
        "Catalogue.SectionNotFound",
        "The requested section could not be found in this course.");

    public static readonly DomainError LessonNotFound = DomainError.NotFound(
        "Catalogue.LessonNotFound",
        "The requested lesson could not be found in this course.");

    public static readonly DomainError CourseNotDraft = DomainError.Conflict(
        "Catalogue.CourseNotDraft",
        "Only draft courses can be deleted.");

    public static readonly DomainError CourseNotPublished = DomainError.Conflict(
        "Catalogue.CourseNotPublished",
        "Only published courses can be unpublished.");

    public static readonly DomainError CourseAlreadyPublished = DomainError.Conflict(
        "Catalogue.CourseAlreadyPublished",
        "The course has already been published.");

    public static readonly DomainError MissingTitle = DomainError.Conflict(
        "Catalogue.MissingTitle",
        "A course needs a title before it can be published.");

    public static readonly DomainError MissingDescription = DomainError.Conflict(
        "Catalogue.MissingDescription",
        "A course needs a short description before it can be published.");

    public static readonly DomainError InvalidPrice = DomainError.Conflict(
        "Catalogue.InvalidPrice",
        "A course needs a non-negative price before it can be published.");

    public static readonly DomainError NoSections = DomainError.Conflict(
        "Catalogue.NoSections",
        "A course needs at least one section before it can be published.");

    public static readonly DomainError EmptySection = DomainError.Conflict(
        "Catalogue.EmptySection",
        "Every section needs at least one lesson before a course can be published.");
}
