using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.Abstractions;

internal static class SaveChangesResultExtensions
{
    internal static Result ToResult(this SaveChangesResult result) => result.Outcome switch
    {
        SaveOutcome.Saved => Result.Success(),
        SaveOutcome.Conflict => Result.Failure(PaymentsApplicationErrors.SaveConflict),
        SaveOutcome.TemporaryError => Result.Failure(PaymentsApplicationErrors.TemporaryError),
        _ => Result.Failure(PaymentsApplicationErrors.SaveFailed)
    };
}
