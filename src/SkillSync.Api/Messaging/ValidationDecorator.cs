using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Api.Messaging;

internal sealed class ValidationCommandHandler<TCommand>(
    ICommandHandler<TCommand> inner,
    IEnumerable<ICommandValidator<TCommand>> validators)
    : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> Handle(
        TCommand command,
        CancellationToken cancellationToken)
    {
        foreach (var validator in validators)
        {
            var validationResult = validator.Validate(command);

            if (validationResult.IsFailure)
                return validationResult;
        }

        return await inner.Handle(command, cancellationToken);
    }
}

internal sealed class ValidationCommandHandler<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IEnumerable<ICommandValidator<TCommand>> validators)
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> Handle(
        TCommand command,
        CancellationToken cancellationToken)
    {
        foreach (var validator in validators)
        {
            var validationResult = validator.Validate(command);

            if (validationResult.IsFailure)
                return Result.Failure<TResponse>(validationResult.Error);
        }

        return await inner.Handle(command, cancellationToken);
    }
}
