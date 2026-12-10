using Microsoft.Extensions.DependencyInjection;

using SkillSync.Api.Messaging;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Api.IntegrationTests.Messaging;

public class DecoratorRegistrationTests
{
    [Fact]
    public async Task Validation_failure_short_circuits_the_inner_handler()
    {
        var services = CreateServices(isValid: false);
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var handler = scope.ServiceProvider
            .GetRequiredService<ICommandHandler<PingCommand, string>>();

        var result = await handler.Handle(new PingCommand("hi"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Ping.Invalid", result.Error.Code);
        Assert.False(scope.ServiceProvider.GetRequiredService<PingState>().WasCalled);
    }

    [Fact]
    public async Task Valid_command_reaches_the_handler_through_the_decorators()
    {
        var services = CreateServices(isValid: true);
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var handler = scope.ServiceProvider
            .GetRequiredService<ICommandHandler<PingCommand, string>>();

        var result = await handler.Handle(new PingCommand("hi"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("pong:hi", result.Value);
        Assert.True(scope.ServiceProvider.GetRequiredService<PingState>().WasCalled);
    }

    private static ServiceCollection CreateServices(bool isValid)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddScoped<PingState>();
        services.AddScoped<ICommandHandler<PingCommand, string>, PingHandler>();
        services.AddScoped<ICommandValidator<PingCommand>>(_ => new PingValidator(isValid));
        services.AddCommandDecorators();

        return services;
    }

    public sealed class PingState
    {
        public bool WasCalled { get; set; }
    }

    public sealed record PingCommand(string Value) : ICommand<string>;

    public sealed class PingHandler(PingState state)
        : ICommandHandler<PingCommand, string>
    {
        public Task<Result<string>> Handle(
            PingCommand command,
            CancellationToken cancellationToken)
        {
            state.WasCalled = true;

            return Task.FromResult(Result.Success($"pong:{command.Value}"));
        }
    }

    public sealed class PingValidator(bool isValid) : ICommandValidator<PingCommand>
    {
        public Result Validate(PingCommand command) =>
            isValid
                ? Result.Success()
                : Result.Failure(DomainError.Validation("Ping.Invalid", "Invalid command."));
    }
}
