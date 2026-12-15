namespace SkillSync.Payments.Application.Abstractions;

internal enum WebhookSignatureResult
{
    Valid,
    MissingHeader,
    MalformedHeader,
    NoMatchingSignature,
    TimestampTooOld
}
