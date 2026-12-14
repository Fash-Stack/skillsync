using SkillSync.SharedKernel.Results;

namespace SkillSync.SharedKernel.Messaging;

public interface ICommandValidator<in TCommand>
{
    Result Validate(TCommand command);
}
