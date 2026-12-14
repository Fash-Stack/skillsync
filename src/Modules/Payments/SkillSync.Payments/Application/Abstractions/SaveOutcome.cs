namespace SkillSync.Payments.Application.Abstractions;

internal enum SaveOutcome
{
    Saved = 0,
    Conflict = 1,
    TemporaryError = 2,
    Failed = 3
}
