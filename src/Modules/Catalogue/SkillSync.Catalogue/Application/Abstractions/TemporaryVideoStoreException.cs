namespace SkillSync.Catalogue.Application.Abstractions;

// Raised by Infrastructure when the store is temporarily unavailable.
// Application catches it and returns a temporary-failure Result instead
// of depending on EF Core or database exception types.
internal sealed class TemporaryVideoStoreException(Exception innerException)
    : Exception("The video store is temporarily unavailable.", innerException);
