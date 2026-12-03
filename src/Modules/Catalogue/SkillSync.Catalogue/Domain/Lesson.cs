namespace SkillSync.Catalogue.Domain;

internal sealed class Lesson
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Type { get; private set; } = null!;
    public string ContentLink { get; private set; } = null!;
    public int DurationMinutes { get; private set; }
    public bool FreePreview { get; private set; }
    public int Position { get; private set; }

    private Lesson()
    {
    }

    internal Lesson(
        string title,
        string type,
        string contentLink,
        int durationMinutes,
        bool freePreview,
        int position)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentLink);
        ArgumentOutOfRangeException.ThrowIfNegative(durationMinutes);
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        Id = Guid.NewGuid();
        Title = title.Trim();
        Type = type.Trim();
        ContentLink = contentLink.Trim();
        DurationMinutes = durationMinutes;
        FreePreview = freePreview;
        Position = position;
    }

    internal void SetPosition(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        Position = position;
    }
}
