using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace FocusBatyr;

/// <summary>An opened floor with access to its ancestors' facts and descriptions.</summary>
public sealed class Scope
{
    private readonly IFactStore store;
    private readonly Scope? parent;
    private readonly Type? floorType;
    private readonly Fact? ownFact;
    private ImmutableDictionary<(Type Type, string Key), Scope> children =
        ImmutableDictionary<(Type Type, string Key), Scope>.Empty;
    private ImmutableDictionary<string, Description> descriptions =
        ImmutableDictionary.Create<string, Description>(StringComparer.Ordinal);
    private ImmutableHashSet<Desk> desks = ImmutableHashSet<Desk>.Empty;
    private FloorState state = FloorState.Empty;
    private Task? loading;
    private Task? savingOwnFact;
    private CancellationTokenSource? cancellation;

    internal Scope(IFactStore store, IFactResolver? resolver)
    {
        this.store = store;
        Resolver = resolver;
        Path = string.Empty;
    }

    private Scope(Scope parent, IFloor floor, Type type, string key)
    {
        this.parent = parent;
        store = parent.store;
        Resolver = parent.Resolver;
        floorType = type;
        Path = FloorPath(parent.Path, type, key);
        ownFact = new Fact(FloorId(Path), type.Name, floor, null, DateTimeOffset.UtcNow, []);
        state = state.Publish(ownFact, accumulates: false);
    }

    /// <summary>Occurs when a desk requests an allowed fact and the fact remains absent.</summary>
    public event Action<Desk, FactKey>? Missing;

    /// <summary>Gets the token canceled when this scope or one of its ancestors is canceled.</summary>
    public CancellationToken Token => CancellationSource().Token;

    /// <summary>Cancels this scope and the scopes and desks below it.</summary>
    public void Cancel() => CancellationSource().Cancel();

    /// <summary>Opens the floor identified by its type and key under this scope.</summary>
    /// <param name="floor">The floor to open.</param>
    /// <returns>The opened scope.</returns>
    public Scope Open(IFloor floor)
    {
        var type = floor.GetType();
        var declaredParent = type.GetInterfaces()
            .FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IFloor<>))
            ?.GetGenericArguments()[0];

        if (declaredParent != floorType)
        {
            throw new FocusException($"Floor '{type.Name}' cannot be opened under '{floorType?.Name ?? "root"}'.");
        }

        var key = (Type: type, Key: floor.Key);
        var current = Volatile.Read(ref children);
        if (current.TryGetValue(key, out var scope))
        {
            return scope;
        }

        var candidate = new Scope(this, floor, key.Type, key.Key);
        return ImmutableInterlocked.GetOrAdd(ref children, key, candidate);
    }

    /// <summary>Opens a desk with the facts visible to the specialist.</summary>
    /// <param name="who">The specialist's name.</param>
    /// <returns>The specialist's desk.</returns>
    public Desk Desk(string who)
    {
        var names = AncestorsAndSelf()
            .SelectMany(scope => Volatile.Read(ref scope.descriptions).Keys)
            .Distinct(StringComparer.Ordinal)
            .Where(name =>
            {
                var seenBy = Describe(name).SeenBy;
                return seenBy is not null && (seenBy.Contains(who) || seenBy.Contains(SeenByAttribute.Everyone));
            });

        return new Desk(this, who, names);
    }

    /// <summary>Opens a desk with an explicit list of facts.</summary>
    /// <param name="who">The specialist's name.</param>
    /// <param name="facts">The facts on the desk.</param>
    /// <returns>The specialist's desk.</returns>
    public Desk Desk(string who, params FactKey[] facts)
    {
        return new Desk(this, who, facts.Select(fact => fact.Name).Distinct(StringComparer.Ordinal));
    }

    /// <summary>Reads the latest fact on the nearest floor that has it.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="key">The named fact key, when reading by name.</param>
    /// <returns>The current fact or null if it is absent.</returns>
    public async Task<Fact<T>?> GetAsync<T>(FactKey<T>? key = null)
    {
        var fact = await ReadLatestAsync(key?.Name ?? typeof(T).Name).ConfigureAwait(false);
        return fact?.As<T>();
    }

    /// <summary>Reads the current facts in write order on each floor, starting with the farthest floor.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="key">The named fact key, when reading by name.</param>
    /// <returns>The facts in the floor chain.</returns>
    public async Task<IReadOnlyList<Fact<T>>> GetAllAsync<T>(FactKey<T>? key = null)
    {
        var facts = await ReadAllAsync(key?.Name ?? typeof(T).Name).ConfigureAwait(false);
        return facts.Select(fact => fact.As<T>()).ToArray();
    }

    /// <summary>Finds a fact by version ID, including a decision that has been superseded.</summary>
    /// <param name="id">The version ID.</param>
    /// <returns>The fact if found.</returns>
    public Task<Fact?> FindAsync(Guid id) => new FactRestoration(store, FindLoaded, []).FindAsync(id);

    /// <summary>Checks whether another author changed an input the decision directly relied on.</summary>
    /// <param name="fact">The decision to check against this scope.</param>
    /// <returns>Whether a direct input has changed.</returns>
    public async Task<bool> IsOutdatedAsync(Fact fact)
    {
        if (fact.BasedOn.Count == 0)
        {
            return false;
        }

        await LoadAsync(default).ConfigureAwait(false);
        return InputsChanged(fact.BasedOn, fact.Author);
    }

    /// <summary>Declares a fact on this scope, inheriting settings left unspecified.</summary>
    /// <param name="name">The fact's name.</param>
    /// <param name="livesOn">The home floor type.</param>
    /// <param name="many">Whether decisions accumulate.</param>
    /// <param name="seenBy">The specialists who see the fact on their automatic desks.</param>
    public void Declare(string name, Type? livesOn = null, bool? many = null, IReadOnlyList<string>? seenBy = null)
    {
        var description = new Description(livesOn, many, seenBy?.ToImmutableArray());
        if (!ImmutableInterlocked.TryAdd(ref descriptions, name, description))
        {
            throw new FocusException($"Fact '{name}' is already described on this floor.");
        }
    }

    internal string Path { get; }

    internal IFactResolver? Resolver { get; }

    internal bool Accumulates(string name) => Describe(name).Many == true;

    internal void ReportMissing(Desk desk, FactKey key)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            scope.Missing?.Invoke(desk, key);
        }
    }

    internal async Task LoadAsync(CancellationToken ct)
    {
        foreach (var scope in AncestorsAndSelf().Reverse())
        {
            await scope.LoadFloorAsync().WaitAsync(ct).ConfigureAwait(false);
        }
    }

    internal void Observe(Desk desk)
    {
        if (!desk.Token.IsCancellationRequested && ImmutableInterlocked.Update(ref desks, set => set.Add(desk)))
        {
            desk.Token.Register(() => ImmutableInterlocked.Update(ref desks, set => set.Remove(desk)));
        }
    }

    internal bool InputsChanged(IEnumerable<Fact> inputs, string? author)
    {
        foreach (var slot in inputs.GroupBy(input => input.Name, StringComparer.Ordinal))
        {
            var current = Latest(slot.Key);
            if (current is not null && current.Author != author && slot.All(input => input.Id != current.Id))
            {
                return true;
            }
        }

        return false;
    }

    internal async Task<Fact?> ReadLatestAsync(string name, CancellationToken ct = default)
    {
        await LoadAsync(ct).ConfigureAwait(false);
        return Latest(name);
    }

    private Fact? Latest(string name)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            var facts = Volatile.Read(ref scope.state).OnFloor(name);
            if (facts.Count > 0)
            {
                return facts[^1];
            }
        }

        return null;
    }

    internal async Task<IReadOnlyList<Fact>> ReadAllAsync(string name, CancellationToken ct = default)
    {
        await LoadAsync(ct).ConfigureAwait(false);
        var facts = new List<Fact>();
        foreach (var scope in AncestorsAndSelf().Reverse())
        {
            facts.AddRange(Volatile.Read(ref scope.state).OnFloor(name));
        }

        return facts;
    }

    internal async Task<Fact<T>> WriteAsync<T>(Fact<T> fact, CancellationToken ct)
    {
        var description = Describe(fact.Name);
        var home = FindHome(fact.Name, description.LivesOn);
        await LoadAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        // Historical inputs must be retrievable before their original floors are reopened.
        foreach (var scope in AncestorsAndSelf())
        {
            if (scope.ownFact is { } floor && fact.BasedOn.Any(input => input.Id == floor.Id))
            {
                await scope.SaveOwnFactAsync(floor).WaitAsync(ct).ConfigureAwait(false);
            }
        }

        ct.ThrowIfCancellationRequested();
        await store.SaveAsync(home.Path, Snapshot(fact), ct).ConfigureAwait(false);
        ImmutableInterlocked.Update(ref home.state, current => current.Publish(fact, description.Many == true));
        home.CancelChangedDesks(fact.Name);
        return fact;
    }

    private CancellationTokenSource CancellationSource()
    {
        var current = Volatile.Read(ref cancellation);
        if (current is not null)
        {
            return current;
        }

        var created = parent is null ? new CancellationTokenSource() : CancellationTokenSource.CreateLinkedTokenSource(parent.Token);
        current = Interlocked.CompareExchange(ref cancellation, created, null);
        if (current is null)
        {
            return created;
        }

        created.Dispose();
        return current;
    }

    private Task LoadFloorAsync()
    {
        var current = Volatile.Read(ref loading);
        if (current is not null)
        {
            return current;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        current = Interlocked.CompareExchange(ref loading, completion.Task, null);
        if (current is not null)
        {
            return current;
        }

        _ = CompleteLoadAsync(completion);
        return completion.Task;
    }

    private async Task CompleteLoadAsync(TaskCompletionSource completion)
    {
        try
        {
            // A desk can stop waiting without ending a load shared with other desks.
            var records = await store.LoadAsync(Path, CancellationToken.None).ConfigureAwait(false);
            var restoration = new FactRestoration(store, FindLoaded, records);
            var loaded = FloorState.Empty;
            if (ownFact is not null)
            {
                var saved = records.FirstOrDefault(record => record.Id == ownFact.Id);
                var identity = saved is null ? ownFact : await restoration.RestoreAsync(saved).ConfigureAwait(false);
                loaded = loaded.Publish(identity, accumulates: false);
            }

            foreach (var record in records)
            {
                if (record.Id != ownFact?.Id)
                {
                    var fact = await restoration.RestoreAsync(record).ConfigureAwait(false);
                    loaded = loaded.Publish(fact, Accumulates(fact.Name));
                }
            }

            if (ownFact is not null && records.Any(record => record.Id == ownFact.Id))
            {
                _ = Interlocked.CompareExchange(ref savingOwnFact, Task.CompletedTask, null);
            }

            // Writers await this load before publishing their decisions.
            Interlocked.CompareExchange(ref state, loaded, Volatile.Read(ref state));
            completion.SetResult();
        }
        catch (Exception exception)
        {
            _ = Interlocked.CompareExchange(ref loading, null, completion.Task);
            completion.SetException(exception);
        }
    }

    private Task SaveOwnFactAsync(Fact floor)
    {
        var current = Volatile.Read(ref savingOwnFact);
        if (current is not null)
        {
            return current;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        current = Interlocked.CompareExchange(ref savingOwnFact, completion.Task, null);
        if (current is not null)
        {
            return current;
        }

        _ = CompleteOwnFactSaveAsync(floor, completion);
        return completion.Task;
    }

    private async Task CompleteOwnFactSaveAsync(Fact floor, TaskCompletionSource completion)
    {
        try
        {
            await store.SaveAsync(Path, Snapshot(floor), CancellationToken.None).ConfigureAwait(false);
            completion.SetResult();
        }
        catch (Exception exception)
        {
            _ = Interlocked.CompareExchange(ref savingOwnFact, null, completion.Task);
            completion.SetException(exception);
        }
    }

    private Fact? FindLoaded(Guid id)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            if (Volatile.Read(ref scope.state).FactsById.TryGetValue(id, out var fact))
            {
                return fact;
            }
        }

        return null;
    }

    private static StoredFact Snapshot(Fact fact)
    {
        var inputs = fact.BasedOn.Select(input => (input.Id, input.Name)).ToImmutableArray();
        return new StoredFact(fact.Id, fact.Name, fact.Value, fact.Author, fact.CreatedAt, inputs);
    }

    private static string FloorPath(string parentPath, Type type, string key)
    {
        var assemblyPart = Uri.EscapeDataString(type.Assembly.GetName().Name!);
        var typePart = Uri.EscapeDataString(type.FullName!);
        var keyPart = Uri.EscapeDataString(key);
        return $"{parentPath}/{assemblyPart}:{typePart}:{keyPart}";
    }

    private static Guid FloorId(string path)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(path));
        return new Guid(bytes.AsSpan(0, 16), bigEndian: true);
    }

    private void CancelChangedDesks(string name)
    {
        foreach (var desk in Volatile.Read(ref desks))
        {
            desk.CancelIfChanged(name);
        }

        foreach (var child in Volatile.Read(ref children).Values)
        {
            child.CancelChangedDesks(name);
        }
    }

    private Scope FindHome(string name, Type? livesOn)
    {
        if (livesOn is null)
        {
            return this;
        }

        var home = AncestorsAndSelf().FirstOrDefault(scope => scope.floorType == livesOn)
            ?? throw new FocusException($"Fact '{name}' lives on '{livesOn.Name}', which is not open here.");
        var boundary = AncestorsAndSelf().TakeWhile(scope => scope != home)
            .FirstOrDefault(scope => scope.floorType?.IsDefined(typeof(IsolatedAttribute), inherit: false) == true);
        if (boundary is not null)
        {
            throw new FocusException($"Fact '{name}' cannot be written above isolated floor '{boundary.floorType!.Name}'.");
        }

        return home;
    }

    private Description Describe(string name)
    {
        Type? livesOn = null;
        bool? many = null;
        IReadOnlyList<string>? seenBy = null;

        foreach (var scope in AncestorsAndSelf())
        {
            if (Volatile.Read(ref scope.descriptions).TryGetValue(name, out var description))
            {
                livesOn ??= description.LivesOn;
                many ??= description.Many;
                seenBy ??= description.SeenBy;
            }
        }

        return new Description(livesOn, many, seenBy);
    }

    private IEnumerable<Scope> AncestorsAndSelf()
    {
        for (Scope? scope = this; scope is not null; scope = scope.parent)
        {
            yield return scope;
        }
    }

    private sealed record Description(Type? LivesOn, bool? Many, IReadOnlyList<string>? SeenBy);
}
