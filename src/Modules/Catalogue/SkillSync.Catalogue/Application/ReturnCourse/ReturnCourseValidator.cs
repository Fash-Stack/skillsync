using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.ReturnCourse;

internal sealed class ReturnCourseValidator : ICommandValidator<ReturnCourseCommand>
{
    public Result Validate(ReturnCourseCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Length > 1000)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidReturnReason",
                "A return reason of at most 1000 characters is required."));
        }

        return Result.Success();
    }
}
