using System.Diagnostics;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Api.Messaging;

internal sealed class LoggingCommandHandler<TCommand>(
    ICommandHandler<TCommand> inner,
    ILogger<LoggingCommandHandler<TCommand>> logger)
    : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> Handle(
        TCommand command,
        CancellationToken cancellationToken)
    {
        var commandName = typeof(TCommand).Name;
        var stopwatch = Stopwatch.StartNew();

        LoggingDecoratorLogs.Handling(logger, commandName);

        try
        {
            var result = await inner.Handle(command, cancellationToken);
            stopwatch.Stop();

            if (result.IsFailure)
            {
                LoggingDecoratorLogs.Failed(
                    logger,
                    commandName,
                    result.Error.Code,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                LoggingDecoratorLogs.Handled(
                    logger,
                    commandName,
                    stopwatch.ElapsedMilliseconds);
            }

            return result;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();

            LoggingDecoratorLogs.Threw(
                logger,
                exception,
                commandName,
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}

internal sealed class LoggingCommandHandler<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    ILogger<LoggingCommandHandler<TCommand, TResponse>> logger)
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> Handle(
        TCommand command,
        CancellationToken cancellationToken)
    {
        var commandName = typeof(TCommand).Name;
        var stopwatch = Stopwatch.StartNew();

        LoggingDecoratorLogs.Handling(logger, commandName);

        try
        {
            var result = await inner.Handle(command, cancellationToken);
            stopwatch.Stop();

            if (result.IsFailure)
            {
                LoggingDecoratorLogs.Failed(
                    logger,
                    commandName,
                    result.Error.Code,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                LoggingDecoratorLogs.Handled(
                    logger,
                    commandName,
                    stopwatch.ElapsedMilliseconds);
            }

            return result;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();

            LoggingDecoratorLogs.Threw(
                logger,
                exception,
                commandName,
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}

internal static partial class LoggingDecoratorLogs
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Handling command {Command}.")]
    public static partial void Handling(ILogger logger, string command);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Information,
        Message = "Command {Command} handled in {ElapsedMilliseconds} ms.")]
    public static partial void Handled(
        ILogger logger,
        string command,
        long elapsedMilliseconds);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Command {Command} failed with {ErrorCode} in {ElapsedMilliseconds} ms.")]
    public static partial void Failed(
        ILogger logger,
        string command,
        string errorCode,
        long elapsedMilliseconds);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Error,
        Message = "Command {Command} threw in {ElapsedMilliseconds} ms.")]
    public static partial void Threw(
        ILogger logger,
        Exception exception,
        string command,
        long elapsedMilliseconds);
}
