using System.Reflection;

namespace FocusBatyr;

internal sealed record Projection(
    Type View, Type Fact, Type Shown, int Order, string Name,
    Func<IServiceProvider, FloorNode, object, CancellationToken, ValueTask<object?>> Invoke)
{
    internal bool IsText => Shown.IsGenericType && Shown.GetGenericTypeDefinition() == typeof(Text<>);

    internal static Projection AsIs(Type view, Type fact) =>
        new(view, fact, fact, 0, nameof(FocusBatyrBuilder.AllowAsIs), (_, _, value, _) => ValueTask.FromResult<object?>(value));

    internal static Projection FromMethod(
        Type view, int order, MethodInfo method, Func<IServiceProvider, object> resolve, IReadOnlyDictionary<Type, FactKind> kinds,
        NullabilityInfoContext nullability)
    {
        var parameters = method.GetParameters();
        var output = nullability.Create(method.ReturnParameter);
        var shown = ServiceMethod.OutputOf(method.ReturnType);
        var shownNullability = shown == method.ReturnType ? output : output.GenericTypeArguments[0];
        var factParameters = parameters.Where(parameter => kinds.ContainsKey(parameter.ParameterType) &&
            parameter.ParameterType != typeof(CancellationToken) && !ProviderParameter.IsKey(parameter.ParameterType)).ToArray();
        if (!ServiceMethod.IsInstanceMethod(method) || shown.IsValueType || shown.IsByRef || shown.IsByRefLike ||
            shown.IsPointer || shown.IsFunctionPointer ||
            output.ReadState == NullabilityState.Nullable || shownNullability.ReadState == NullabilityState.Nullable ||
            factParameters.Length != 1 || parameters.Any(parameter =>
                parameter != factParameters[0] && parameter.ParameterType != typeof(CancellationToken) &&
                !ProviderParameter.IsKey(parameter.ParameterType)))
        {
            throw new FocusConfigurationException(
                $"Projection {method.DeclaringType}.{method.Name} must be a closed instance method with one fact input, optional floor keys and cancellation, and a non-nullable reference type output.");
        }

        var fact = factParameters[0].ParameterType;
        var serviceMethod = new ServiceMethod(method, shown, resolve);
        return new(view, fact, shown, order, serviceMethod.Name, (services, chain, value, ct) =>
        {
            var arguments = parameters.Select(parameter => parameter == factParameters[0] ? value :
                parameter.ParameterType == typeof(CancellationToken) ? ct :
                FactOperation.GetKey(chain, parameter.ParameterType)).ToArray();
            return serviceMethod.Invoke(serviceMethod.Resolve(services), arguments);
        });
    }
}

internal sealed class ViewProjections(Type view)
{
    private readonly Dictionary<Type, Projection> _shown = [];

    internal IEnumerable<Projection> Texts => _shown.Values.Where(projection => projection.IsText);

    internal void Add(Projection projection)
    {
        if (typeof(Text).IsAssignableFrom(projection.Shown) &&
            (!projection.IsText || projection.Shown.GetGenericArguments()[0] != projection.Fact))
        {
            throw new FocusConfigurationException(
                $"Projection {projection.Name} must return Text<{projection.Fact.Name}> to show text for {projection.Fact}.");
        }

        if (_shown.TryGetValue(projection.Shown, out var previous))
        {
            throw new FocusConfigurationException(
                $"Projections {previous.Name} and {projection.Name} both show {projection.Shown} in view {view}.");
        }

        _shown.Add(projection.Shown, projection);
    }

    internal Projection? Find(Type shown) => _shown.GetValueOrDefault(shown);

    internal Projection Require(Type shown) => Find(shown) ??
        throw new FocusConfigurationException($"View {view} has no projection for {shown}.");
}
