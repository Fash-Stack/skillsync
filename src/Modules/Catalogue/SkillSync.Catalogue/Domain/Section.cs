namespace SkillSync.Catalogue.Domain;

internal sealed class Section
{
    private readonly List<Lesson> _lessons = [];

    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public int Position { get; private set; }

    public IReadOnlyCollection<Lesson> Lessons => _lessons.AsReadOnly();

    private Section()
    {
    }

    internal Section(string title, int position)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        Id = Guid.NewGuid();
        Title = title.Trim();
        Position = position;
    }

    internal void SetTitle(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        Title = title.Trim();
    }

    internal void SetPosition(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        Position = position;
    }

    internal Lesson? FindLesson(Guid lessonId) =>
        _lessons.FirstOrDefault(lesson => lesson.Id == lessonId);

    internal void AddLesson(Lesson lesson) => _lessons.Add(lesson);

    internal bool RemoveLesson(Guid lessonId)
    {
        var lesson = FindLesson(lessonId);

        if (lesson is null)
            return false;

        _lessons.Remove(lesson);

        RenumberLessons();

        return true;
    }

    internal void RenumberLessons()
    {
        for (var index = 0; index < _lessons.Count; index++)
        {
            _lessons[index].SetPosition(index + 1);
        }
    }

    internal void MoveLesson(Guid lessonId, int newPosition)
    {
        var lesson = FindLesson(lessonId);

        if (lesson is null)
            return;

        var currentIndex = _lessons.IndexOf(lesson);
        var targetIndex = Math.Clamp(newPosition, 1, _lessons.Count) - 1;

        if (targetIndex == currentIndex)
            return;

        _lessons.RemoveAt(currentIndex);
        _lessons.Insert(targetIndex, lesson);

        RenumberLessons();
    }
}
