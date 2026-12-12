using SkillSync.SharedKernel.Messaging;

namespace SkillSync.ArchitectureTests;

public class MessagingRulesTests
{
    [Theory]
    [MemberData(nameof(ModuleCatalog.Modules), MemberType = typeof(ModuleCatalog))]
    public void Command_handlers_are_internal_sealed_and_in_application(string module)
    {
        var handlers = ModuleCatalog.Load(module).GetTypes()
            .Where(IsConcrete)
            .Where(type => ImplementsGeneric(type, typeof(ICommandHandler<>))
                        || ImplementsGeneric(type, typeof(ICommandHandler<,>)))
            .ToList();

        Assert.All(handlers, handler =>
        {
            Assert.False(handler.IsVisible, $"{handler.FullName} must be internal.");
            Assert.True(handler.IsSealed, $"{handler.FullName} must be sealed.");
            Assert.StartsWith($"SkillSync.{module}.Application", handler.Namespace);
        });
    }

    [Theory]
    [MemberData(nameof(ModuleCatalog.Modules), MemberType = typeof(ModuleCatalog))]
    public void Query_handlers_are_internal_sealed_and_in_application(string module)
    {
        var handlers = ModuleCatalog.Load(module).GetTypes()
            .Where(IsConcrete)
            .Where(type => ImplementsGeneric(type, typeof(IQueryHandler<,>)))
            .ToList();

        Assert.All(handlers, handler =>
        {
            Assert.False(handler.IsVisible, $"{handler.FullName} must be internal.");
            Assert.True(handler.IsSealed, $"{handler.FullName} must be sealed.");
            Assert.StartsWith($"SkillSync.{module}.Application", handler.Namespace);
        });
    }

    [Theory]
    [MemberData(nameof(ModuleCatalog.Modules), MemberType = typeof(ModuleCatalog))]
    public void Commands_are_internal_sealed_and_in_application(string module)
    {
        var commands = ModuleCatalog.Load(module).GetTypes()
            .Where(IsConcrete)
            .Where(type => typeof(ICommand).IsAssignableFrom(type)
                        || ImplementsGeneric(type, typeof(ICommand<>)))
            .ToList();

        Assert.All(commands, command =>
        {
            Assert.False(command.IsVisible, $"{command.FullName} must be internal.");
            Assert.True(command.IsSealed, $"{command.FullName} must be sealed.");
            Assert.StartsWith($"SkillSync.{module}.Application", command.Namespace);
        });
    }

    [Theory]
    [MemberData(nameof(ModuleCatalog.Modules), MemberType = typeof(ModuleCatalog))]
    public void Queries_are_internal_sealed_and_in_application(string module)
    {
        var queries = ModuleCatalog.Load(module).GetTypes()
            .Where(IsConcrete)
            .Where(type => ImplementsGeneric(type, typeof(IQuery<>)))
            .ToList();

        Assert.All(queries, query =>
        {
            Assert.False(query.IsVisible, $"{query.FullName} must be internal.");
            Assert.True(query.IsSealed, $"{query.FullName} must be sealed.");
            Assert.StartsWith($"SkillSync.{module}.Application", query.Namespace);
        });
    }

    private static bool IsConcrete(Type type) =>
        !type.IsAbstract && !type.IsInterface;

    private static bool ImplementsGeneric(Type type, Type openGenericInterface) =>
        type.GetInterfaces().Any(candidate =>
            candidate.IsGenericType &&
            candidate.GetGenericTypeDefinition() == openGenericInterface);
}
