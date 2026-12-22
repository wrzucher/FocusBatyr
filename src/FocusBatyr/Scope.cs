using System.Collections.Immutable;

namespace FocusBatyr;

/// <summary>An opened floor with access to its ancestors' facts and descriptions.</summary>
public sealed class Scope
{
    private readonly IFactStore store;
    private readonly Scope? parent;
    private readonly Type? floorType;
    private readonly ScopeAddress address;
    private readonly CancellationTokenSource cancellation = new();
    private ChildCache children = new(ImmutableDictionary<(string Name, string Key), WeakReference<Scope>>.Empty, 0);
    private DeskCache desks = new([], 0);
    private ImmutableDictionary<string, Description> descriptions =
        ImmutableDictionary.Create<string, Description>(StringComparer.Ordinal);
    private int canceling;
    private long changes;

    internal Scope(IFactStore store, IFactResolver? resolver)
    {
        this.store = store;
        Resolver = resolver;
        address = ScopeAddress.Root;
    }

    private Scope(Scope parent, Type type, string key)
    {
        this.parent = parent;
        store = parent.store;
        Resolver = parent.Resolver;
        floorType = type;
        address = parent.address.Child(type.Name, key);
    }

    /// <summary>Occurs when a desk requests an allowed fact and the fact remains absent.</summary>
    public event Action<Desk, FactKey>? Missing;

    /// <summary>Gets the token canceled when this scope or one of its ancestors is canceled.</summary>
    public CancellationToken Token => cancellation.Token;

    /// <summary>Cancels this scope and the scopes and desks below it.</summary>
    public void Cancel()
    {
        List<Exception>? errors = null;
        CancelTree(ref errors);
        if (errors is not null)
        {
            throw new AggregateException(errors);
        }
    }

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

        var key = (type.Name, floor.Key);
        Scope? candidate = null;
        while (true)
        {
            var current = Volatile.Read(ref children);
            var generation = GC.CollectionCount(0);
            // Address entries can be pruned on the next open after a collection.
            var live = current.Generation == generation
                ? current.Items
                : current.Items.RemoveRange(current.Items.Where(entry => !entry.Value.TryGetTarget(out _)).Select(entry => entry.Key));
            if (live.TryGetValue(key, out var entry) && entry.TryGetTarget(out var scope))
            {
                if (scope.floorType != type)
                {
                    throw new FocusException($"Floor name '{type.Name}' is already used by another type.");
                }

                if (current.Generation == generation || PublishChildren(current, live, generation))
                {
                    return WithParentCancellation(scope);
                }

                continue;
            }

            candidate ??= new Scope(this, type, key.Key);
            if (PublishChildren(current, live.SetItem(key, new WeakReference<Scope>(candidate)), generation))
            {
                return WithParentCancellation(candidate);
            }
        }
    }

    /// <summary>Opens a desk with the facts visible to the specialist in ordinal name order.</summary>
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
            })
            .Order(StringComparer.Ordinal);

        return OpenDesk(who, names);
    }

    /// <summary>Opens a desk with facts in the supplied order.</summary>
    /// <param name="who">The specialist's name.</param>
    /// <param name="facts">The facts on the desk.</param>
    /// <returns>The specialist's desk.</returns>
    public Desk Desk(string who, params FactKey[] facts)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return OpenDesk(who, facts.Select(fact => fact.Name).Where(seen.Add));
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
        var name = key?.Name ?? typeof(T).Name;
        var facts = await ReadAllAsync(name, Accumulates(name), default).ConfigureAwait(false);
        return facts.Select(fact => fact.As<T>()).ToArray();
    }

    /// <summary>Finds a fact by version ID, including a decision that has been superseded.</summary>
    /// <param name="id">The version ID.</param>
    /// <returns>The fact if found.</returns>
    public async Task<Fact?> FindAsync(Guid id)
    {
        var record = await store.FindAsync(id, default).ConfigureAwait(false);
        return record is null ? null : await RestoreAsync(record, default).ConfigureAwait(false);
    }

    /// <summary>Checks whether another author changed an input the decision directly relied on.</summary>
    /// <param name="fact">The decision to check against this scope.</param>
    /// <returns>Whether a direct input has changed.</returns>
    public Task<bool> IsOutdatedAsync(Fact fact) => InputsChangedAsync(fact.BasedOn, fact.Author);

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

    internal IFactResolver? Resolver { get; }

    internal bool Accumulates(string name) => Describe(name).Many == true;

    internal long ReadVersion()
    {
        long version = 0;
        foreach (var scope in AncestorsAndSelf())
        {
            version += Volatile.Read(ref scope.changes);
        }

        return version;
    }

    internal void ReportMissing(Desk desk, FactKey key)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            scope.Missing?.Invoke(desk, key);
        }
    }

    internal async Task<bool> InputsChangedAsync(IEnumerable<Fact> inputs, string? author)
    {
        foreach (var slot in inputs.GroupBy(input => input.Name, StringComparer.Ordinal))
        {
            var current = await LatestRecordAsync(slot.Key, default).ConfigureAwait(false);
            if (current is not null && current.Author != author && slot.All(input => input.Id != current.Id))
            {
                return true;
            }
        }

        return false;
    }

    internal async Task<Fact?> ReadLatestAsync(string name, CancellationToken ct = default)
    {
        var record = await LatestRecordAsync(name, ct).ConfigureAwait(false);
        return record is null ? null : await RestoreAsync(record, ct).ConfigureAwait(false);
    }

    internal async Task<IReadOnlyList<Fact>> ReadAllAsync(string name, bool accumulates, CancellationToken ct)
    {
        var facts = new List<Fact>();
        foreach (var scope in AncestorsAndSelf().Reverse())
        {
            if (accumulates)
            {
                var records = await store.AllAsync(scope.address, name, ct).ConfigureAwait(false);
                foreach (var record in records)
                {
                    facts.Add(await RestoreAsync(record, ct).ConfigureAwait(false));
                }
            }
            else if (await store.LatestAsync(scope.address, name, ct).ConfigureAwait(false) is { } record)
            {
                facts.Add(await RestoreAsync(record, ct).ConfigureAwait(false));
            }
        }

        return facts;
    }

    internal async Task<Fact<T>> WriteAsync<T>(Fact<T> fact, CancellationToken ct)
    {
        if (fact.Value is IFloor || typeof(IFloor).IsAssignableFrom(typeof(T)))
        {
            throw new FocusException("A floor value cannot be written as a fact.");
        }

        var home = FindHome(fact.Name, Describe(fact.Name).LivesOn);
        ct.ThrowIfCancellationRequested();
        var inputs = fact.BasedOn.Select(input => (input.Id, input.Name)).ToImmutableArray();
        var record = new StoredFact(fact.Id, fact.Name, fact.Value, fact.Author, fact.CreatedAt, inputs);
        await store.SaveAsync(home.address, record, ct).ConfigureAwait(false);
        // Readers that finish taking an input after notification can detect the overlapping save.
        Interlocked.Increment(ref home.changes);
        await home.CancelChangedDesksAsync(fact.Name, fact.Author).ConfigureAwait(false);
        return fact;
    }

    private async Task<StoredFact?> LatestRecordAsync(string name, CancellationToken ct)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            var record = await store.LatestAsync(scope.address, name, ct).ConfigureAwait(false);
            if (record is not null)
            {
                return record;
            }
        }

        return null;
    }

    private async Task<Fact> RestoreAsync(StoredFact record, CancellationToken ct)
    {
        var inputs = ImmutableArray.CreateBuilder<Fact>(record.BasedOn.Count);
        foreach (var (id, name) in record.BasedOn)
        {
            if (id == Guid.Empty)
            {
                inputs.Add(Fact.EmptySlot(name));
            }
            else
            {
                var input = await store.FindAsync(id, ct).ConfigureAwait(false)
                    ?? throw new FocusException($"Input '{name}' ({id}) for fact '{record.Name}' is missing from the store.");
                inputs.Add(ToFact(input, []));
            }
        }

        return ToFact(record, inputs.MoveToImmutable());
    }

    private static Fact ToFact(StoredFact record, IReadOnlyList<Fact> inputs) =>
        new(record.Id, record.Name, record.Value, record.Author, record.CreatedAt, inputs);

    private bool PublishChildren(ChildCache current, ImmutableDictionary<(string Name, string Key), WeakReference<Scope>> items, int generation)
    {
        var updated = new ChildCache(items, generation);
        return ReferenceEquals(Interlocked.CompareExchange(ref children, updated, current), current);
    }

    private Scope WithParentCancellation(Scope child)
    {
        if (Token.IsCancellationRequested)
        {
            child.Cancel();
        }

        return child;
    }

    private Desk OpenDesk(string who, IEnumerable<string> names)
    {
        var desk = new Desk(this, who, names);
        var reference = new WeakReference<Desk>(desk);
        ImmutableInterlocked.Update(ref desks, (current, item) =>
        {
            var generation = GC.CollectionCount(0);
            var live = current.Generation == generation
                ? current.Items
                : current.Items.RemoveAll(entry => !entry.TryGetTarget(out _));
            return new DeskCache(live.Add(item), generation);
        }, reference);
        if (Token.IsCancellationRequested)
        {
            desk.Cancel();
        }

        return desk;
    }

    private void CancelTree(ref List<Exception>? errors)
    {
        if (Interlocked.Exchange(ref canceling, 1) != 0)
        {
            return;
        }

        TryCancel(cancellation.Cancel, ref errors);
        foreach (var reference in Volatile.Read(ref desks).Items)
        {
            if (reference.TryGetTarget(out var desk))
            {
                TryCancel(desk.Cancel, ref errors);
            }
        }

        foreach (var reference in Volatile.Read(ref children).Items.Values)
        {
            if (reference.TryGetTarget(out var child))
            {
                child.CancelTree(ref errors);
            }
        }
    }

    private static void TryCancel(Action cancel, ref List<Exception>? errors)
    {
        try
        {
            cancel();
        }
        catch (AggregateException exception)
        {
            errors ??= [];
            errors.AddRange(exception.InnerExceptions);
        }
    }

    private async Task CancelChangedDesksAsync(string name, string? author)
    {
        foreach (var reference in Volatile.Read(ref desks).Items)
        {
            if (reference.TryGetTarget(out var desk) && desk.Who != author)
            {
                await desk.CancelIfChangedAsync(name).ConfigureAwait(false);
            }
        }

        foreach (var reference in Volatile.Read(ref children).Items.Values)
        {
            if (reference.TryGetTarget(out var child))
            {
                await child.CancelChangedDesksAsync(name, author).ConfigureAwait(false);
            }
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

    private sealed record ChildCache(
        ImmutableDictionary<(string Name, string Key), WeakReference<Scope>> Items, int Generation);

    private sealed record DeskCache(ImmutableList<WeakReference<Desk>> Items, int Generation);

    private sealed record Description(Type? LivesOn, bool? Many, IReadOnlyList<string>? SeenBy);
}
