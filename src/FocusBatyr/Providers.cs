using System.Reflection;

namespace FocusBatyr;

/// <summary>Marks a service method as the provider for its return fact kind.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class ProvidesAttribute : Attribute
{
    /// <summary>Marks a method as a raw fact provider.</summary>
    public ProvidesAttribute() { }
}

/// <summary>Identifies the key of a floor in a provider's current chain.</summary>
public readonly struct Key<TFloor> where TFloor : IFloor
{
    internal Key(string value) => Value = value;

    /// <summary>Gets the string key of the floor.</summary>
    public string Value { get; }
}

internal sealed record ProviderExecution(FactProvider Provider, IReadOnlyList<StoredEntry> Inputs, Episode? Episode)
{
    internal IReadOnlyList<EntryId> InputIds { get; } = Array.AsReadOnly(Inputs.Select(input => input.Id).ToArray());
}

internal enum ParameterSource { Fact, List, Key, Facts, Cancellation, Texts }

internal sealed record ProviderParameter(
    ParameterSource Source, Type Type, bool Optional = false, Projection? Projection = null)
{
    internal static bool IsKey(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Key<>);
    }

    internal static ProviderParameter Bind(
        ParameterInfo parameter, Type output, IReadOnlyDictionary<Type, FactKind> kinds,
        NullabilityInfoContext nullability, Type? view, ViewProjections? projections)
    {
        var type = parameter.ParameterType;
        if (type == typeof(CancellationToken))
        {
            return new(ParameterSource.Cancellation, type);
        }

        if (type == (view is null ? typeof(IFacts) : typeof(IFacts<>).MakeGenericType(view)))
        {
            return new(ParameterSource.Facts, type);
        }

        if (IsKey(type))
        {
            return new(ParameterSource.Key, type);
        }

        var all = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);
        var item = all ? type.GetGenericArguments()[0] : type;
        var optional = nullability.Create(parameter).ReadState == NullabilityState.Nullable;
        if (view is not null && all && item == typeof(Text))
        {
            return new(ParameterSource.Texts, item);
        }

        var projection = projections?.Find(item);
        var input = projection?.Fact ?? item;
        if ((projections is null ? !typeof(Text).IsAssignableFrom(item) : projection is not null) &&
            kinds.TryGetValue(input, out var kind) && kind.Accumulates == all &&
            (!all || projection is null || projection.IsText))
        {
            if (input == output && !optional)
            {
                throw new FocusConfigurationException(
                    $"Provider {parameter.Member.DeclaringType}.{parameter.Member.Name} requires its own kind {input}.");
            }

            return new(all ? ParameterSource.List : ParameterSource.Fact, item, optional, projection);
        }

        throw new FocusConfigurationException(
            $"Provider {parameter.Member.DeclaringType}.{parameter.Member.Name} has unsupported parameter {parameter.Name} of type {type}.");
    }
}

internal sealed record FactProvider(
    ServiceMethod Method, Type Kind, IReadOnlyList<ProviderParameter> Parameters, Type? View,
    Func<FactOperation, ProviderCall, object>? ViewFacts)
{
    internal string Author => Method.Author;
    internal string Name => Method.Name;
}

internal sealed class ServiceMethod(MethodInfo method, Func<IServiceProvider, object> resolve,
    Func<object, object?[], ValueTask<object?>> invoke)
{
    internal ServiceMethod(MethodInfo method, Type output, Func<IServiceProvider, object> resolve)
        : this(method, resolve, CreateInvoker(method, output)) { }

    internal string Author => method.DeclaringType?.Name ?? method.Name;
    internal string Name => method.DeclaringType is { } type ? $"{type}.{method.Name}" : method.Name;

    internal object Resolve(IServiceProvider services) => resolve(services);

    internal ValueTask<object?> Invoke(object service, object?[] arguments) =>
        invoke(service, arguments);

    internal static bool IsInstanceMethod(MethodInfo method) =>
        method.DeclaringType is { IsClass: true, IsAbstract: false } && !method.IsStatic && !method.ContainsGenericParameters;

    internal static Type OutputOf(Type type)
    {
        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(Task<>) || definition == typeof(ValueTask<>))
            {
                return type.GetGenericArguments()[0];
            }
        }

        return type;
    }

    private static Func<object, object?[], ValueTask<object?>> CreateInvoker(MethodInfo method, Type output)
    {
        var unwrap = CreateUnwrap(method.ReturnType, output);
        return (service, arguments) => unwrap(method.Invoke(service, BindingFlags.DoNotWrapExceptions, null, arguments, null));
    }

    private static Func<object?, ValueTask<object?>> CreateUnwrap(Type returnType, Type output)
    {
        var definition = returnType.IsGenericType ? returnType.GetGenericTypeDefinition() : null;
        var awaiter = definition == typeof(Task<>) ? nameof(UnwrapTask) :
            definition == typeof(ValueTask<>) ? nameof(UnwrapValueTask) : null;
        return awaiter is null ? ValueTask.FromResult : typeof(ServiceMethod)
            .GetMethod(awaiter, BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(output).CreateDelegate<Func<object?, ValueTask<object?>>>();
    }

    private static async ValueTask<object?> UnwrapTask<T>(object? result) => await (Task<T>)result!;
    private static async ValueTask<object?> UnwrapValueTask<T>(object? result) => await (ValueTask<T>)result!;
}
