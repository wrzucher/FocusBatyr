using System.Reflection;

namespace FocusBatyr;

/// <summary>Collects floor and fact-kind declarations for a FocusBatyr store.</summary>
public sealed class FocusBatyrBuilder
{
    private readonly HashSet<Type> _floors = [];
    private readonly HashSet<Type> _attributedKinds = [];
    private readonly HashSet<Assembly> _providerAssemblies = [];
    private readonly HashSet<Assembly> _projectionAssemblies = [];
    private readonly HashSet<Type> _views = [];
    private readonly List<(FactProvider Provider, Type Floor)> _fluentProviders = [];
    private readonly List<Projection> _fluentProjections = [];
    private readonly List<(Type Type, Func<FactKind> Build)> _fluentKinds = [];

    internal FocusBatyrBuilder() { }

    /// <summary>Registers closed floor types declared in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder FloorsFromAssemblyOf<T>()
    {
        _floors.UnionWith(typeof(T).Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters && typeof(IFloor).IsAssignableFrom(type) && type != typeof(IFloor)));
        return this;
    }

    /// <summary>Registers closed fact kinds declared by attributes in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder FactsFromAssemblyOf<T>()
    {
        _attributedKinds.UnionWith(typeof(T).Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters && type.GetCustomAttributesData()
                .Any(attribute => IsKindAttribute(attribute.AttributeType))));
        return this;
    }

    /// <summary>Declares the home floor and options for <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder Kind<T>(Action<KindBuilder<T>> declare) where T : class
    {
        var builder = new KindBuilder<T>();
        declare(builder);
        _fluentKinds.Add((typeof(T), builder.Build));
        return this;
    }

    /// <summary>Registers providers declared in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder ProvidersFromAssemblyOf<T>()
    {
        _providerAssemblies.Add(typeof(T).Assembly);
        return this;
    }

    /// <summary>Registers closed view types declared in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder ViewsFromAssemblyOf<T>()
    {
        _views.UnionWith(typeof(T).Assembly.GetTypes().Where(type =>
            type != typeof(IView) && !type.ContainsGenericParameters && typeof(IView).IsAssignableFrom(type)));
        return this;
    }

    /// <summary>Registers projection methods declared in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder ProjectionsFromAssemblyOf<T>()
    {
        _projectionAssemblies.Add(typeof(T).Assembly);
        return this;
    }

    /// <summary>Allows the view to read the specified fact kind unchanged.</summary>
    public FocusBatyrBuilder AllowAsIs<TView, TFact>() where TView : IView where TFact : class
    {
        _fluentProjections.Add(Projection.AsIs(typeof(TView), typeof(TFact)));
        return this;
    }

    /// <summary>Registers a function that projects the specified fact for the view.</summary>
    public FocusBatyrBuilder Project<TView, TFact, TShown>(Func<TFact, TShown> project, int order = 0)
        where TView : IView where TFact : class where TShown : class
    {
        _fluentProjections.Add(new(typeof(TView), typeof(TFact), typeof(TShown), order,
            $"{project.Method.DeclaringType}.{project.Method.Name}",
            (_, _, value, _) => ValueTask.FromResult<object?>(project((TFact)value))));
        return this;
    }

    /// <summary>Registers a function that computes the fact for the view.</summary>
    /// <param name="provide">Receives the operation's service scope, view facts, home floor key, and cancellation token.</param>
    /// <exception cref="FocusConfigurationException">The specified floor differs from the fact's home floor when the store configuration is built.</exception>
    public FocusBatyrBuilder Provide<TView, TFloor, TFact>(
        Func<IServiceProvider, IFacts<TView>, Key<TFloor>, CancellationToken, Task<TFact?>> provide)
        where TView : IView where TFloor : IFloor where TFact : class
    {
        var method = new ServiceMethod(provide.Method, services => services,
            async (services, args) => await provide((IServiceProvider)services, (IFacts<TView>)args[0]!,
                (Key<TFloor>)args[1]!, (CancellationToken)args[2]!));
        ProviderParameter[] parameters =
        [
            new(ParameterSource.Facts, typeof(IFacts<TView>)),
            new(ParameterSource.Key, typeof(Key<TFloor>)),
            new(ParameterSource.Cancellation, typeof(CancellationToken))
        ];
        _fluentProviders.Add((new(method, typeof(TFact), parameters, typeof(TView), CreateViewFacts<TView>), typeof(TFloor)));
        return this;
    }

    internal IEnumerable<AttributedServiceMethod> GetAssemblyMethods()
    {
        foreach (var assembly in _providerAssemblies.Union(_projectionAssemblies))
        {
            foreach (var type in assembly.GetTypes().Where(type => !type.ContainsGenericParameters))
            {
                foreach (var method in AttributedServiceMethod.On(type))
                {
                    if (method.IsProjection ? _projectionAssemblies.Contains(assembly) : _providerAssemblies.Contains(assembly))
                    {
                        yield return method;
                    }
                }
            }
        }
    }

    internal FocusConfiguration Build(ServiceDiscovery discovery)
    {
        var parents = _floors.ToDictionary(floor => floor, ParentOf);
        foreach (var (floor, parent) in parents)
        {
            if (parent is not null && !parents.ContainsKey(parent))
            {
                throw new FocusConfigurationException($"Floor {floor} declares unregistered parent {parent}.");
            }
        }

        foreach (var floor in parents.Keys)
        {
            var path = new List<Type>();
            for (Type? step = floor; step is not null; step = parents[step])
            {
                if (path.Contains(step))
                {
                    throw new FocusConfigurationException($"Floor cycle {string.Join(" -> ", path.Append(step))}.");
                }

                path.Add(step);
            }
        }

        var fluentKinds = new Dictionary<Type, FactKind>();
        foreach (var (type, build) in _fluentKinds)
        {
            var kind = build();
            if (fluentKinds.TryGetValue(type, out var previous) && previous != kind)
            {
                throw new FocusConfigurationException($"Fact kind {type} has conflicting fluent declarations.");
            }

            fluentKinds[type] = kind;
        }

        var kinds = new Dictionary<Type, FactKind>();
        foreach (var type in _attributedKinds.Union(fluentKinds.Keys))
        {
            var attributed = ReadKind(type);
            var fluent = fluentKinds.GetValueOrDefault(type);
            if (attributed is not null && fluent is not null && attributed != fluent)
            {
                var attributedFloor = attributed.HomeFloor;
                var fluentFloor = fluent.HomeFloor;
                if (attributedFloor is null || fluentFloor is null)
                {
                    throw new FocusConfigurationException(
                        $"Fact kind {type} cannot be local and declare home floor {attributedFloor ?? fluentFloor}.");
                }

                throw new FocusConfigurationException(
                    $"Fact kind {type} has conflicting attribute and fluent declarations for {attributedFloor} and {fluentFloor}.");
            }

            var kind = (fluent ?? attributed)!;
            if (kind.HomeFloor is { } home && !parents.ContainsKey(home))
            {
                throw new FocusConfigurationException($"Fact kind {type} declares unregistered home floor {home}.");
            }

            if (kind.Accumulates && (kind.StaleAfter is not null || kind.StaleBehavior == StaleBehavior.Cascade))
            {
                throw new FocusConfigurationException($"Accumulating fact kind {type} cannot expire or use cascade staleness.");
            }

            kinds.Add(type, kind);
        }

        foreach (var group in kinds.Keys.GroupBy(type => type.Name, StringComparer.Ordinal))
        {
            var first = group.First();
            var other = group.FirstOrDefault(type => type.Namespace != first.Namespace);
            if (other is not null)
            {
                throw new FocusConfigurationException($"Fact kinds {first} and {other} share the simple name {group.Key}.");
            }
        }

        var methods = discovery.Find().ToArray();
        var viewTypes = _views.Union(_fluentProjections.Select(projection => projection.View))
            .Union(_fluentProviders.Select(item => item.Provider.View).OfType<Type>())
            .Union(methods.Select(item => item.Declaration.View).OfType<Type>());
        var views = viewTypes.ToDictionary(view => view, view => new ViewProjections(view));
        BuildProjections(kinds, views, methods);
        var providers = BuildProviders(kinds, views, methods);
        return new(parents, kinds, providers, views);
    }

    private void BuildProjections(IReadOnlyDictionary<Type, FactKind> kinds,
        IReadOnlyDictionary<Type, ViewProjections> views, IEnumerable<RegisteredServiceMethod> methods)
    {
        foreach (var projection in _fluentProjections)
        {
            if (!kinds.ContainsKey(projection.Fact))
            {
                throw new FocusConfigurationException($"Projection {projection.Name} uses unregistered kind {projection.Fact}.");
            }

            views[projection.View].Add(projection);
        }

        var nullability = new NullabilityInfoContext();
        foreach (var (declaration, resolve) in methods.Where(item => item.Declaration.IsProjection))
        {
            var view = declaration.View!;
            var order = (int?)declaration.Attribute.NamedArguments
                .FirstOrDefault(argument => argument.MemberName == nameof(ProjectsAttribute<IView>.Order)).TypedValue.Value ?? 0;
            views[view].Add(Projection.FromMethod(view, order, declaration.Method, resolve, kinds, nullability));
        }
    }

    private Dictionary<Type, FactProvider> BuildProviders(
        IReadOnlyDictionary<Type, FactKind> kinds, IReadOnlyDictionary<Type, ViewProjections> views,
        IEnumerable<RegisteredServiceMethod> methods)
    {
        var providers = new Dictionary<Type, FactProvider>();
        var nullability = new NullabilityInfoContext();
        foreach (var group in methods.Where(item => !item.Declaration.IsProjection).GroupBy(item => item.Declaration.Method))
        {
            var method = group.Key;
            var service = method.DeclaringType!;
            if (group.Count() != 1)
            {
                throw new FocusConfigurationException($"Provider {service}.{method.Name} must declare a single Provides attribute.");
            }

            var output = ServiceMethod.OutputOf(method.ReturnType);
            if (!ServiceMethod.IsInstanceMethod(method) ||
                !kinds.ContainsKey(output))
            {
                throw new FocusConfigurationException(
                    $"Provider {service}.{method.Name} must be a closed instance method on a concrete service and return a registered fact kind.");
            }

            if (kinds[output].Accumulates)
            {
                throw new FocusConfigurationException(
                    $"Provider {service}.{method.Name} cannot produce accumulating fact kind {output}.");
            }

            var (declaration, resolve) = group.Single();
            var view = declaration.View;
            var projections = view is null ? null : RequireView(views, view);
            var parameters = method.GetParameters()
                .Select(parameter => ProviderParameter.Bind(parameter, output, kinds, nullability, view, projections)).ToArray();
            var factory = view is null ? null : typeof(FocusBatyrBuilder)
                .GetMethod(nameof(CreateViewFacts), BindingFlags.Static | BindingFlags.NonPublic)!
                .MakeGenericMethod(view).CreateDelegate<Func<FactOperation, ProviderCall, object>>();
            AddProvider(new(new ServiceMethod(method, output, resolve), output, parameters, view, factory));
        }

        foreach (var (provider, floor) in _fluentProviders)
        {
            if (!kinds.TryGetValue(provider.Kind, out var kind))
            {
                throw new FocusConfigurationException($"Provider {provider.Name} must return a registered fact kind: {provider.Kind}.");
            }

            if (kind.Accumulates)
            {
                throw new FocusConfigurationException($"Provider {provider.Name} cannot produce accumulating fact kind {provider.Kind}.");
            }

            if (kind.Local || floor != kind.HomeFloor)
            {
                throw new FocusConfigurationException(kind.Local
                    ? $"Provider {provider.Name} cannot produce local fact kind {provider.Kind}: Provide requires the kind's home floor."
                    : $"Provider {provider.Name} uses floor {floor}, but fact kind {provider.Kind} lives on {kind.HomeFloor}.");
            }

            AddProvider(provider);
        }

        return providers;

        void AddProvider(FactProvider provider)
        {
            if (providers.TryGetValue(provider.Kind, out var previous))
            {
                throw new FocusConfigurationException($"Providers {previous.Name} and {provider.Name} both produce {provider.Kind}.");
            }

            providers.Add(provider.Kind, provider);
        }
    }

    private static object CreateViewFacts<TView>(FactOperation operation, ProviderCall call) where TView : IView =>
        new ViewFacts<TView>(operation, call);

    internal static ViewProjections RequireView(IReadOnlyDictionary<Type, ViewProjections> views, Type view) =>
        views.TryGetValue(view, out var projections) ? projections :
            throw new FocusConfigurationException($"View {view} is not registered.");

    private static Type? ParentOf(Type floor)
    {
        var parents = floor.GetInterfaces().Where(type => IsGeneric(type, typeof(IFloor<>)))
            .Select(type => type.GetGenericArguments()[0]).ToArray();
        return parents.Length switch
        {
            0 => null,
            1 => parents[0],
            _ => throw new FocusConfigurationException($"Floor {floor} declares multiple parents {string.Join(", ", parents.AsEnumerable())}.")
        };
    }

    private static FactKind? ReadKind(Type type)
    {
        var attributes = type.GetCustomAttributesData().Where(attribute => IsKindAttribute(attribute.AttributeType)).ToArray();
        if (attributes.Length == 0)
        {
            return null;
        }

        var local = attributes.Any(attribute => attribute.AttributeType == typeof(LocalAttribute));
        var homes = attributes.Where(attribute => IsGeneric(attribute.AttributeType, typeof(LivesOnAttribute<>)))
            .Select(attribute => attribute.AttributeType.GetGenericArguments()[0]).ToArray();
        if (local && homes.Length != 0)
        {
            throw new FocusConfigurationException(
                $"Fact kind {type} cannot be local and declare home floor {homes[0]}.");
        }

        if (homes.Length > 1)
        {
            throw new FocusConfigurationException($"Fact kind {type} declares multiple home floors {string.Join(", ", homes.AsEnumerable())}.");
        }

        var accumulates = type.IsDefined(typeof(AccumulatesAttribute));
        var staleAfter = type.GetCustomAttribute<StaleAfterAttribute>();
        var behavior = type.GetCustomAttribute<StaleBehaviorAttribute>();
        if (local)
        {
            if (accumulates || staleAfter is not null || behavior is not null)
            {
                throw new FocusConfigurationException(
                    $"Local fact kind {type} cannot use [Accumulates], [StaleAfter] or [StaleBehavior].");
            }

            return new(null, false, null, StaleBehavior.NoAction);
        }

        if (homes.Length == 0)
        {
            throw new FocusConfigurationException($"Fact kind {type} needs a home floor.");
        }

        return new(homes[0], accumulates,
            staleAfter is null ? null : TimeSpan.FromSeconds(staleAfter.Seconds), behavior?.Behavior ?? StaleBehavior.NoAction);
    }

    private static bool IsKindAttribute(Type type) =>
        type == typeof(LocalAttribute) || IsGeneric(type, typeof(LivesOnAttribute<>)) ||
        type == typeof(AccumulatesAttribute) || type == typeof(StaleAfterAttribute) ||
        type == typeof(StaleBehaviorAttribute);

    private static bool IsGeneric(Type type, Type definition) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == definition;
}

internal sealed record FocusConfiguration(
    IReadOnlyDictionary<Type, Type?> Parents,
    IReadOnlyDictionary<Type, FactKind> Kinds,
    IReadOnlyDictionary<Type, FactProvider> Providers,
    IReadOnlyDictionary<Type, ViewProjections> Views);
