namespace SkillSync.Payments.Application.Abstractions;

internal readonly record struct SaveChangesResult(SaveOutcome Outcome)
{
    public bool IsSuccess => Outcome == SaveOutcome.Saved;

    public bool IsConflict => Outcome == SaveOutcome.Conflict;

    public bool IsTemporaryError => Outcome == SaveOutcome.TemporaryError;
}
