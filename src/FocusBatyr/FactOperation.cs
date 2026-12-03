using System.Reflection;

namespace FocusBatyr;

internal sealed record FactResolution(IReadOnlyList<StoredEntry> Entries, MissingFact? Missing = null)
{
    internal static FactResolution Single(StoredEntry entry) => new([entry]);
    internal static FactResolution Absent(MissingFact missing) => new([], missing);
}

internal sealed record ResolutionPath(FloorNode Floor, Type Kind, ResolutionPath? Parent)
{
    internal IEnumerable<ResolutionPath> Up()
    {
        for (ResolutionPath? node = this; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }
}

internal sealed record ProviderCall(Type Kind, FloorNode Home, ResolutionPath Path, CancellationToken Token)
{
    internal List<StoredEntry> Inputs { get; } = [];
    internal Episode? Episode { get; init; }
}

internal sealed class FactOperation(ScopeStore store, FloorNode chain, IServiceProvider services, CancellationToken token)
{
    private readonly Dictionary<(FloorNode Home, Type Kind), MissingFact> _nullResults = [];

    internal CancellationToken Token => token;

    internal Entry<T> Entry<T>(StoredEntry entry) where T : class => new(entry, store);

    internal Entry<T> Entry<T>(StoredEntry entry, T value) where T : class => new(entry, store, value);

    internal ViewProjections View(Type view) => store.View(view);

    internal FocusMissingFactException Missing(Type kind, MissingFact missing) =>
        new(kind, missing, store.Explain(missing));

    internal async Task<ProjectedResolution> ProjectAsync(Projection projection, bool all, bool compute,
        ProviderCall? caller, Episode? episode, CancellationToken ct)
    {
        var result = await ReadAsync(projection.Fact, all, compute, caller, ct);
        var entries = new List<ProjectedEntry>();
        foreach (var entry in result.Entries)
        {
            ct.ThrowIfCancellationRequested();
            object value;
            try
            {
                value = await projection.Invoke(services, caller?.Home ?? chain, entry.Value, ct)
                    ?? throw new InvalidOperationException("The projection returned null.");
            }
            catch (Exception exception) when (!(exception is OperationCanceledException && ct.IsCancellationRequested))
            {
                throw new FocusException(
                    $"Projection {projection.Name} failed while showing {projection.Fact}.", exception);
            }

            entries.Add(new(entry, value));
            episode?.Inputs.Add(new(entry.Id, projection, (value as Text)?.Value));
        }

        ct.ThrowIfCancellationRequested();
        return new(entries, result.Missing);
    }

    internal async Task<IReadOnlyList<Text>> TextsAsync(Type view, IReadOnlyList<Type> excluded,
        bool compute, ProviderCall? caller, Episode? episode, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var projections = View(view).Texts.Where(projection => !excluded.Contains(projection.Fact))
            .OrderBy(projection => store.HomeDepth(projection.Fact))
            .ThenBy(projection => projection.Order)
            .ThenBy(projection => projection.Fact.Name, StringComparer.Ordinal)
            .ThenBy(projection => projection.Fact.AssemblyQualifiedName, StringComparer.Ordinal);
        var texts = new List<Text>();
        foreach (var projection in projections)
        {
            var result = await ProjectAsync(projection, store.Kind(projection.Fact).Accumulates,
                compute, caller, episode, ct);
            texts.AddRange(result.Entries.Select(entry => (Text)entry.Value));
        }

        return texts.AsReadOnly();
    }

    internal async Task<FactResolution> ReadAsync(
        Type type, bool all, bool compute, ProviderCall? caller, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var kind = store.Kind(type);
        if (kind.Accumulates != all)
        {
            throw new InvalidOperationException(kind.Accumulates
                ? $"Fact kind {type} accumulates. Read it with ReadAllAsync or GetAllAsync."
                : $"Fact kind {type} is single-value. Read it with ReadAsync or GetAsync.");
        }

        var leaf = caller?.Home ?? chain;
        FactResolution result;
        if (caller?.Kind == type)
        {
            result = new(caller.Home.Active(type).ToArray(),
                new MissingFact($"No previous version of {type.Name} is stored on its home floor."));
        }
        else if (compute && !all)
        {
            result = await ResolveAsync(leaf, type, caller?.Path, ct);
        }
        else
        {
            var entries = all
                ? leaf.Up().Reverse().SelectMany(floor => floor.Active(type))
                : leaf.Up().SelectMany(floor => floor.Active(type)).Take(1);
            result = new(entries.ToArray());
        }

        caller?.Inputs.AddRange(result.Entries);
        return result;
    }

    private Task<FactResolution> ResolveAsync(
        FloorNode leaf, Type type, ResolutionPath? parent, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var kind = store.Kind(type);
        var home = leaf.Up().FirstOrDefault(floor => floor.Floor == kind.HomeFloor);
        var path = new ResolutionPath(home ?? leaf, type, parent);
        bool SameFact(ResolutionPath step) => step.Floor == path.Floor && step.Kind == type;
        if (parent?.Up().Any(SameFact) == true)
        {
            var cycle = path.Up().Reverse().SkipWhile(step => !SameFact(step));
            throw new FocusCycleException(string.Join(" -> ", cycle.Select(step => step.Kind.Name)));
        }

        var provider = home is null ? null : store.Provider(type);
        return ResolveSingleAsync(leaf, path, home, provider, ct);
    }

    private async Task<FactResolution> ResolveSingleAsync(
        FloorNode leaf, ResolutionPath path, FloorNode? home, FactProvider? provider, CancellationToken ct)
    {
        MissingFact? failure = null;
        foreach (var floor in leaf.Up())
        {
            var entry = floor.Active(path.Kind).LastOrDefault();
            if (entry is not null && await IsFreshAsync(entry, path, ct))
            {
                return FactResolution.Single(entry);
            }

            if (floor == home && provider is not null)
            {
                var computed = await ComputeAsync(provider, home, path, entry, ct);
                if (computed.Entries.Count != 0)
                {
                    return computed;
                }

                failure = computed.Missing;
            }
        }

        return FactResolution.Absent(failure ?? new MissingFact(home is null
            ? $"Home floor {store.Kind(path.Kind).HomeFloor.Name} for {path.Kind.Name} is absent from the chain."
            : $"No fresh entry or provider is available for {path.Kind.Name}."));
    }

    private async Task<bool> IsFreshAsync(StoredEntry entry, ResolutionPath path, CancellationToken ct)
    {
        if (store.IsDirectlyStale(entry))
        {
            return false;
        }

        if (store.Kind(entry.Kind).StaleBehavior != StaleBehavior.Cascade)
        {
            return true;
        }

        var unchanged = true;
        foreach (var inputs in entry.Inputs.Where(input => input.Kind != entry.Kind).GroupBy(input => input.Kind))
        {
            // If a newer input is already visible, there is no old input left to refresh.
            if (inputs.Any(input => !store.StillServes(entry.Floor, input, includeStale: true)))
            {
                unchanged = false;
                continue;
            }

            if (!store.Kind(inputs.Key).Accumulates)
            {
                var current = await ResolveAsync(entry.Floor, inputs.Key, path, ct);
                unchanged &= inputs.All(input => current.Entries.Contains(input));
            }
        }

        return unchanged;
    }

    private async Task<FactResolution> ComputeAsync(
        FactProvider provider, FloorNode home, ResolutionPath path, StoredEntry? stale,
        CancellationToken ct)
    {
        var key = (home, provider.Kind);
        if (_nullResults.TryGetValue(key, out var previous))
        {
            Withdraw(stale, provider);
            return FactResolution.Absent(previous);
        }

        var call = new ProviderCall(provider.Kind, home, path, ct)
        {
            Episode = provider.View is null ? null : new Episode(provider.View)
        };
        var arguments = new object?[provider.Parameters.Count];
        for (var index = 0; index < arguments.Length; index++)
        {
            var parameter = provider.Parameters[index];
            if (parameter.Source is ParameterSource.Fact or ParameterSource.List)
            {
                var all = parameter.Source == ParameterSource.List;
                object?[] values;
                MissingFact? missing;
                if (parameter.Projection is { } projection)
                {
                    var input = await ProjectAsync(projection, all, compute: true, call, call.Episode, ct);
                    values = input.Entries.Select(entry => entry.Value).ToArray();
                    missing = input.Missing;
                }
                else
                {
                    var input = await ReadAsync(parameter.Type, all, compute: true, call, ct);
                    values = input.Entries.Select(entry => entry.Value).ToArray();
                    missing = input.Missing;
                }

                if (!all && !parameter.Optional && values.Length == 0)
                {
                    Withdraw(stale, provider);
                    return FactResolution.Absent(new MissingFact(
                        $"{provider.Name} could not run: required input {parameter.Type.Name} is unavailable.",
                        missing, Inputs: call.Inputs.ToArray()));
                }

                arguments[index] = all ? Values(parameter.Type, values) : values.FirstOrDefault();
            }
            else
            {
                arguments[index] = parameter.Source switch
                {
                    ParameterSource.Key => GetKey(home, parameter.Type),
                    ParameterSource.Facts => provider.ViewFacts?.Invoke(this, call) ?? new OperationFacts(this, call),
                    ParameterSource.Texts => await TextsAsync(provider.View!, provider.Parameters
                        .Select(input => input.Projection?.Fact).OfType<Type>().ToArray(),
                        compute: true, call, call.Episode, ct),
                    _ => ct
                };
            }
        }

        ct.ThrowIfCancellationRequested();
        object? value;
        ProviderExecution execution;
        try
        {
            var service = provider.Method.Resolve(services);
            try
            {
                value = await provider.Method.Invoke(service, arguments);
            }
            finally
            {
                execution = store.RecordExecution(provider, call.Inputs, call.Episode);
            }
        }
        catch (FocusMissingFactException exception)
        {
            Withdraw(stale, provider);
            return FactResolution.Absent(new MissingFact(
                $"{provider.Name} could not obtain a required input.", exception.Missing, call.Episode, call.Inputs.DistinctBy(input => input.Id).ToArray()));
        }
        catch (Exception exception) when (exception is not FocusException &&
            !(exception is OperationCanceledException && ct.IsCancellationRequested))
        {
            throw new FocusException($"Provider {provider.Name} failed while computing {provider.Kind}.", exception);
        }

        ct.ThrowIfCancellationRequested();
        if (value is null)
        {
            var missing = new MissingFact($"{provider.Name} returned null for {provider.Kind.Name}.",
                Episode: execution.Episode, Inputs: execution.Inputs);
            _nullResults[key] = missing;
            Withdraw(stale, provider);
            return FactResolution.Absent(missing);
        }

        var computed = store.Append(home, provider.Kind, value, provider.ServiceType.Name,
            execution: execution);
        return FactResolution.Single(computed);
    }

    private void Withdraw(StoredEntry? entry, FactProvider provider)
    {
        if (entry is not null && entry.Floor.Active(entry.Kind).Contains(entry))
        {
            store.Change(entry, EntryChangeKind.Retract, provider.ServiceType.Name, because: null);
        }
    }

    internal static object? GetKey(FloorNode home, Type parameterType)
    {
        var keyType = Nullable.GetUnderlyingType(parameterType) ?? parameterType;
        var floor = keyType.GetGenericArguments()[0];
        var node = home.Up().FirstOrDefault(node => node.Floor == floor);
        if (node is not null)
        {
            return Activator.CreateInstance(keyType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, [node.Key], null);
        }

        return keyType != parameterType ? null : throw new FocusException($"Required floor {floor} is absent from the chain.");
    }

    private static Array Values(Type item, object?[] entries)
    {
        var values = Array.CreateInstance(item, entries.Length);
        Array.Copy(entries, values, entries.Length);

        return values;
    }
}
