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

internal sealed record ProviderExecution(FactProvider Provider, FloorNode Chain, IReadOnlyList<StoredEntry> Inputs)
{
    internal IReadOnlyList<EntryId> InputIds { get; } = Array.AsReadOnly(Inputs.Select(input => input.Id).ToArray());
}

internal enum ParameterSource { Fact, List, Key, Facts, Cancellation }

internal sealed record ProviderParameter(ParameterSource Source, Type Type, bool Optional)
{
    internal static ProviderParameter Bind(
        ParameterInfo parameter, Type output, IReadOnlyDictionary<Type, FactKind> kinds,
        NullabilityInfoContext nullability)
    {
        var type = parameter.ParameterType;
        var optional = nullability.Create(parameter).ReadState == NullabilityState.Nullable;
        if (type == typeof(CancellationToken))
        {
            return new(ParameterSource.Cancellation, type, false);
        }

        if (type == typeof(IFacts))
        {
            return new(ParameterSource.Facts, type, false);
        }

        var key = Nullable.GetUnderlyingType(type) ?? type;
        if (key.IsGenericType && key.GetGenericTypeDefinition() == typeof(Key<>))
        {
            return new(ParameterSource.Key, key, key != type);
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            var item = type.GetGenericArguments()[0];
            if (kinds.TryGetValue(item, out var listKind) && listKind.Accumulates)
            {
                return new(ParameterSource.List, item, false);
            }
        }

        if (kinds.TryGetValue(type, out var kind) && !kind.Accumulates)
        {
            if (type == output && !optional)
            {
                throw new FocusConfigurationException(
                    $"Provider {parameter.Member.DeclaringType}.{parameter.Member.Name} requires its own kind {type}.");
            }

            return new(ParameterSource.Fact, type, optional);
        }

        throw new FocusConfigurationException(
            $"Provider {parameter.Member.DeclaringType}.{parameter.Member.Name} has unsupported parameter {parameter.Name} of type {type}.");
    }
}

internal sealed class FactProvider
{
    private readonly Func<object?, ValueTask<object?>> _unwrap;

    internal FactProvider(MethodInfo method, Type kind, ProviderParameter[] parameters)
    {
        Method = method;
        Kind = kind;
        Parameters = parameters;
        var returnType = method.ReturnType;
        var awaiter = returnType == typeof(Task<>).MakeGenericType(kind) ? nameof(UnwrapTask)
            : returnType == typeof(ValueTask<>).MakeGenericType(kind) ? nameof(UnwrapValueTask)
            : null;
        _unwrap = awaiter is null ? ValueTask.FromResult : typeof(FactProvider)
            .GetMethod(awaiter, BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(kind).CreateDelegate<Func<object?, ValueTask<object?>>>();
    }

    internal MethodInfo Method { get; }
    internal Type Kind { get; }
    internal Type ServiceType => Method.DeclaringType!;
    internal string Name => $"{ServiceType}.{Method.Name}";
    internal IReadOnlyList<ProviderParameter> Parameters { get; }

    internal ValueTask<object?> Invoke(object service, object?[] arguments) =>
        _unwrap(Method.Invoke(service, BindingFlags.DoNotWrapExceptions, null, arguments, null));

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

    private static async ValueTask<object?> UnwrapTask<T>(object? result) => await (Task<T>)result!;
    private static async ValueTask<object?> UnwrapValueTask<T>(object? result) => await (ValueTask<T>)result!;
}
