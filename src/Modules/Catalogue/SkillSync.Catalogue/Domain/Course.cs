using SkillSync.Catalogue.Domain.Events;
using SkillSync.SharedKernel.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Domain;

internal sealed class Course
{
    private readonly List<Section> _sections = [];
    private readonly List<IDomainEvent> _domainEvents = [];

    public Guid Id { get; private set; }
    public Guid InstructorId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? ShortDescription { get; private set; }
    public string Level { get; private set; } = null!;
    public string Language { get; private set; } = null!;
    public long Price { get; private set; }
    public string Currency { get; private set; } = null!;
    public CourseStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? PublishedAtUtc { get; private set; }
    public string? ReturnedReason { get; private set; }
    public bool HasEverBeenPublished { get; private set; }
    public uint Version { get; private set; }

    public IReadOnlyCollection<Section> Sections => _sections.AsReadOnly();
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    private Course()
    {
    }

    public static Course Create(
        Guid instructorId,
        string title,
        long price,
        string currency,
        string level,
        string language,
        DateTimeOffset createdAtUtc)
    {
        if (instructorId == Guid.Empty)
            throw new ArgumentException("Instructor id must not be empty.", nameof(instructorId));

        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(level);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        return new Course
        {
            Id = Guid.NewGuid(),
            InstructorId = instructorId,
            Title = title.Trim(),
            Price = price,
            Currency = currency.Trim().ToUpperInvariant(),
            Level = level.Trim(),
            Language = language.Trim(),
            Status = CourseStatus.Draft,
            CreatedAtUtc = createdAtUtc.ToUniversalTime()
        };
    }

    public bool IsOwnedBy(Guid userId) => InstructorId == userId;

    public Result UpdateDetails(
        string title,
        string? shortDescription,
        long price,
        string currency,
        string level,
        string language)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return guard;

        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(level);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        Title = title.Trim();
        ShortDescription = shortDescription?.Trim();
        Price = price;
        Currency = currency.Trim().ToUpperInvariant();
        Level = level.Trim();
        Language = language.Trim();

        return Result.Success();
    }

    public Result<Guid> AddSection(string title, int? position = null)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return Result.Failure<Guid>(guard.Error);

        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var targetPosition = position is null
            ? _sections.Count + 1
            : Math.Clamp(position.Value, 1, _sections.Count + 1);

        var section = new Section(title, targetPosition);

        _sections.Insert(targetPosition - 1, section);

        RenumberSections();

        return Result.Success(section.Id);
    }

    public Result RemoveSection(Guid sectionId)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return guard;

        var section = FindSection(sectionId);

        if (section is null)
            return Result.Failure(CatalogueErrors.SectionNotFound);

        _sections.Remove(section);

        RenumberSections();

        return Result.Success();
    }

    public Section? FindSection(Guid sectionId) =>
        _sections.FirstOrDefault(section => section.Id == sectionId);

    public Lesson? FindLesson(Guid lessonId) =>
        _sections.SelectMany(section => section.Lessons).FirstOrDefault(lesson => lesson.Id == lessonId);

    public Result MoveSection(Guid sectionId, int newPosition)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return guard;

        var section = FindSection(sectionId);

        if (section is null)
            return Result.Failure(CatalogueErrors.SectionNotFound);

        var currentIndex = _sections.IndexOf(section);
        var targetIndex = Math.Clamp(newPosition, 1, _sections.Count) - 1;

        if (targetIndex != currentIndex)
        {
            _sections.RemoveAt(currentIndex);
            _sections.Insert(targetIndex, section);

            RenumberSections();
        }

        return Result.Success();
    }

    public Result<Guid> AddLesson(
        Guid sectionId,
        string title,
        string type,
        string contentLink,
        int durationMinutes,
        bool freePreview,
        int? position = null)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return Result.Failure<Guid>(guard.Error);

        var section = FindSection(sectionId);

        if (section is null)
            return Result.Failure<Guid>(CatalogueErrors.SectionNotFound);

        var targetPosition = position ?? section.Lessons.Count + 1;

        var lesson = new Lesson(title, type, contentLink, durationMinutes, freePreview, targetPosition);

        section.AddLesson(lesson);
        section.RenumberLessons();

        return Result.Success(lesson.Id);
    }

    public Result RemoveLesson(Guid sectionId, Guid lessonId)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return guard;

        var section = FindSection(sectionId);

        if (section is null)
            return Result.Failure(CatalogueErrors.SectionNotFound);

        if (!section.RemoveLesson(lessonId))
            return Result.Failure(CatalogueErrors.LessonNotFound);

        return Result.Success();
    }

    public Result MoveLesson(Guid sectionId, Guid lessonId, int newPosition)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return guard;

        var section = FindSection(sectionId);

        if (section is null)
            return Result.Failure(CatalogueErrors.SectionNotFound);

        if (section.FindLesson(lessonId) is null)
            return Result.Failure(CatalogueErrors.LessonNotFound);

        section.MoveLesson(lessonId, newPosition);

        return Result.Success();
    }

    public Result Submit()
    {
        if (Status != CourseStatus.Draft)
            return Result.Failure(CatalogueErrors.CourseNotDraft);

        if (string.IsNullOrWhiteSpace(Title))
            return Result.Failure(CatalogueErrors.MissingTitle);

        if (string.IsNullOrWhiteSpace(ShortDescription))
            return Result.Failure(CatalogueErrors.MissingDescription);

        if (Price < 0)
            return Result.Failure(CatalogueErrors.InvalidPrice);

        if (_sections.Count == 0)
            return Result.Failure(CatalogueErrors.NoSections);

        if (_sections.Any(section => section.Lessons.Count == 0))
            return Result.Failure(CatalogueErrors.EmptySection);

        if (_sections
            .SelectMany(section => section.Lessons)
            .Any(lesson => lesson.Type == LessonTypes.Video && lesson.VideoStatus != VideoStatus.Ready))
        {
            return Result.Failure(CatalogueErrors.VideoNotReady);
        }

        Status = CourseStatus.InReview;
        ReturnedReason = null;

        return Result.Success();
    }

    public Result Approve(DateTimeOffset publishedAtUtc)
    {
        if (Status != CourseStatus.InReview)
            return Result.Failure(CatalogueErrors.CourseNotInReview);

        Status = CourseStatus.Published;
        PublishedAtUtc = publishedAtUtc.ToUniversalTime();
        HasEverBeenPublished = true;

        _domainEvents.Add(new CoursePublishedDomainEvent(
            Guid.NewGuid(),
            Id,
            InstructorId,
            publishedAtUtc.UtcDateTime));

        return Result.Success();
    }

    public Result Return(string reason)
    {
        if (Status != CourseStatus.InReview)
            return Result.Failure(CatalogueErrors.CourseNotInReview);

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(CatalogueErrors.MissingReturnReason);

        Status = CourseStatus.Draft;
        ReturnedReason = reason.Trim();

        return Result.Success();
    }

    public Result Archive(DateTimeOffset archivedAtUtc)
    {
        if (Status != CourseStatus.Published)
            return Result.Failure(CatalogueErrors.CourseNotPublished);

        Status = CourseStatus.Archived;

        _domainEvents.Add(new CourseArchivedDomainEvent(
            Guid.NewGuid(),
            Id,
            InstructorId,
            archivedAtUtc.UtcDateTime));

        return Result.Success();
    }

    public Result Restore()
    {
        if (Status != CourseStatus.Archived)
            return Result.Failure(CatalogueErrors.CourseNotArchived);

        Status = CourseStatus.Draft;
        ReturnedReason = null;

        return Result.Success();
    }

    public Result AttachVideoAsset(Guid lessonId, string uploadId)
    {
        var guard = EnsureDraft();

        if (guard.IsFailure)
            return guard;

        var lesson = FindLesson(lessonId);

        if (lesson is null)
            return Result.Failure(CatalogueErrors.LessonNotFound);

        if (lesson.Type != LessonTypes.Video)
            return Result.Failure(CatalogueErrors.LessonNotVideo);

        return lesson.StartUpload(uploadId);
    }

    public Result ApplyVideoAssetCreated(Guid lessonId, string assetId, string? playbackId) =>
        FindLesson(lessonId) is { } lesson
            ? lesson.AssignAsset(assetId, playbackId)
            : Result.Failure(CatalogueErrors.LessonNotFound);

    public Result MarkVideoProcessing(Guid lessonId) =>
        FindLesson(lessonId) is { } lesson
            ? lesson.MarkProcessing()
            : Result.Failure(CatalogueErrors.LessonNotFound);

    public Result MarkVideoReady(Guid lessonId, string? assetId, string? playbackId, int? lengthSeconds, long? sizeBytes) =>
        FindLesson(lessonId) is { } lesson
            ? lesson.MarkReady(assetId, playbackId, lengthSeconds, sizeBytes)
            : Result.Failure(CatalogueErrors.LessonNotFound);

    public Result MarkVideoFailed(Guid lessonId) =>
        FindLesson(lessonId) is { } lesson
            ? lesson.MarkFailed()
            : Result.Failure(CatalogueErrors.LessonNotFound);

    public void ClearDomainEvents() => _domainEvents.Clear();

    public Lesson? FindLessonByVideoAsset(string? assetId) =>
        string.IsNullOrWhiteSpace(assetId)
            ? null
            : _sections.SelectMany(section => section.Lessons)
                .FirstOrDefault(lesson => lesson.VideoAssetId == assetId);

    public Lesson? FindLessonByVideoUpload(string? uploadId) =>
        string.IsNullOrWhiteSpace(uploadId)
            ? null
            : _sections.SelectMany(section => section.Lessons)
                .FirstOrDefault(lesson => lesson.VideoUploadId == uploadId);

    public Result EnsureDraft()
    {
        if (Status != CourseStatus.Draft)
            return Result.Failure(CatalogueErrors.CourseNotEditable);

        return Result.Success();
    }

    private void RenumberSections()
    {
        for (var index = 0; index < _sections.Count; index++)
        {
            _sections[index].SetPosition(index + 1);
        }
    }
}
