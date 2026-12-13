using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Domain;

internal static class CatalogueErrors
{
    public static readonly DomainError MissingSubject = DomainError.Unauthorized(
        "Catalogue.MissingSubject",
        "The request has no valid user identity.");

    public static readonly DomainError NotCourseOwner = DomainError.Forbidden(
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
        "Only draft courses can be submitted for review.");

    public static readonly DomainError CourseNotInReview = DomainError.Conflict(
        "Catalogue.CourseNotInReview",
        "Only courses in review can be approved or returned.");

    public static readonly DomainError CourseNotPublished = DomainError.Conflict(
        "Catalogue.CourseNotPublished",
        "Only published courses can be archived.");

    public static readonly DomainError CourseNotArchived = DomainError.Conflict(
        "Catalogue.CourseNotArchived",
        "Only archived courses can be restored.");

    public static readonly DomainError CourseNotEditable = DomainError.Conflict(
        "Catalogue.CourseNotEditable",
        "Only draft courses can be edited. Archive the course, restore it and edit it again.");

    public static readonly DomainError CourseNotDeletable = DomainError.Conflict(
        "Catalogue.CourseNotDeletable",
        "Only draft courses that were never published can be deleted.");

    public static readonly DomainError MissingReturnReason = DomainError.Conflict(
        "Catalogue.MissingReturnReason",
        "A course returned to draft needs a reason.");

    public static readonly DomainError ConcurrencyConflict = DomainError.Conflict(
        "Catalogue.ConcurrencyConflict",
        "The course was changed by someone else. Reload it and try again.");

    public static readonly DomainError MissingTitle = DomainError.Conflict(
        "Catalogue.MissingTitle",
        "A course needs a title before it can be submitted for review.");

    public static readonly DomainError MissingDescription = DomainError.Conflict(
        "Catalogue.MissingDescription",
        "A course needs a short description before it can be submitted for review.");

    public static readonly DomainError InvalidPrice = DomainError.Conflict(
        "Catalogue.InvalidPrice",
        "A course needs a non-negative price before it can be submitted for review.");

    public static readonly DomainError NoSections = DomainError.Conflict(
        "Catalogue.NoSections",
        "A course needs at least one section before it can be submitted for review.");

    public static readonly DomainError EmptySection = DomainError.Conflict(
        "Catalogue.EmptySection",
        "Every section needs at least one lesson before a course can be submitted for review.");

    public static readonly DomainError VideoNotReady = DomainError.Conflict(
        "Catalogue.VideoNotReady",
        "Every video lesson needs a ready video before a course can be submitted for review.");

    public static readonly DomainError InvalidVideoStatusMove = DomainError.Conflict(
        "Catalogue.InvalidVideoStatusMove",
        "The video is not in a status that allows this change.");

    public static readonly DomainError VideoNotFound = DomainError.NotFound(
        "Catalogue.VideoNotFound",
        "No lesson in this course has a video with the given asset id.");

    public static readonly DomainError LessonNotVideo = DomainError.NotFound(
        "Catalogue.LessonNotVideo",
        "The requested lesson is not a video lesson.");

    public static readonly DomainError LessonNotFreePreview = DomainError.Conflict(
        "Catalogue.LessonNotFreePreview",
        "The requested lesson is not a free preview lesson.");

    public static readonly DomainError InvalidWebhookSignature = DomainError.Unauthorized(
        "Catalogue.InvalidWebhookSignature",
        "The webhook signature is missing or invalid.");

    public static readonly DomainError InvalidWebhookPayload = DomainError.Validation(
        "Catalogue.InvalidWebhookPayload",
        "The webhook payload is malformed.");

    public static readonly DomainError TemporaryWebhookFailure = DomainError.Problem(
        "Catalogue.TemporaryWebhookFailure",
        "A temporary error occurred while processing the webhook.");

    public static readonly DomainError InvalidVideoFileType = DomainError.Validation(
        "Catalogue.InvalidVideoFileType",
        "The video file type must be one of the allowed values.");

    public static readonly DomainError VideoFileTooLarge = DomainError.Validation(
        "Catalogue.VideoFileTooLarge",
        "The video file exceeds the maximum allowed size.");
}
