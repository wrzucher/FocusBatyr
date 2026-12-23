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
    private TaskCompletionSource? watchSignal;
    private ImmutableDictionary<WatchRegistration, Desk> activeWatches = ImmutableDictionary<WatchRegistration, Desk>.Empty;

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
    public Task<bool> IsOutdatedAsync(Fact fact) => HasUnseenAsync(fact.BasedOn, fact.Author);

    /// <summary>Returns the current replacements and accumulating items the decision's author did not take.</summary>
    /// <param name="fact">The decision to check against this scope.</param>
    /// <returns>The unseen facts in direct input order, with their own direct inputs restored.</returns>
    public async Task<IReadOnlyList<Fact>> UnseenAsync(Fact fact)
    {
        var unseen = ImmutableArray.CreateBuilder<Fact>();
        await foreach (var record in UnseenRecordsAsync(fact.BasedOn, fact.Author, firstOnly: false).ConfigureAwait(false))
        {
            unseen.Add(await RestoreAsync(record, default).ConfigureAwait(false));
        }

        return unseen.ToImmutable();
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

    /// <summary>Reports whether decisions for a fact accumulate in this scope.</summary>
    /// <param name="fact">The fact key or value type.</param>
    /// <returns>The nearest declared accumulation setting, or false if none is specified.</returns>
    public bool Accumulates(FactKey fact) => Accumulates(fact.Name);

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

    internal IDisposable KeepWatchAlive(Desk desk)
    {
        var root = this;
        while (root.parent is { } ancestor)
        {
            root = ancestor;
        }

        var registration = new WatchRegistration(root);
        ImmutableInterlocked.TryAdd(ref root.activeWatches, registration, desk);
        return registration;
    }

    internal Task NextWatchChange()
    {
        var current = Volatile.Read(ref watchSignal);
        if (current is not null)
        {
            return current.Task;
        }

        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return (Interlocked.CompareExchange(ref watchSignal, signal, null) ?? signal).Task;
    }

    internal void ReportMissing(Desk desk, FactKey key)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            scope.Missing?.Invoke(desk, key);
        }
    }

    internal async Task<bool> HasUnseenAsync(IEnumerable<Fact> inputs, string? author)
    {
        await foreach (var _ in UnseenRecordsAsync(inputs, author, firstOnly: true).ConfigureAwait(false))
        {
            return true;
        }

        return false;
    }

    private async IAsyncEnumerable<StoredFact> UnseenRecordsAsync(IEnumerable<Fact> inputs, string? author, bool firstOnly)
    {
        foreach (var slot in inputs.GroupBy(input => input.Name, StringComparer.Ordinal))
        {
            var observations = slot.Where(input => input.Id != Guid.Empty);
            var taken = observations.Select(input => input.Id).ToHashSet();
            if (Accumulates(slot.Key))
            {
                var earliestTaken = observations.Select(input => input.CreatedAt).DefaultIfEmpty(DateTimeOffset.MinValue).Min();
                await foreach (var record in UnseenAccumulatedAsync(slot.Key, taken, earliestTaken, author, firstOnly).ConfigureAwait(false))
                {
                    yield return record;
                }
            }
            else if (await LatestRecordAsync(slot.Key, default).ConfigureAwait(false) is { } current
                && IsUnseenVersion(current, taken, author))
            {
                yield return current;
            }
        }
    }

    private async IAsyncEnumerable<StoredFact> UnseenAccumulatedAsync(
        string name, HashSet<Guid> taken, DateTimeOffset earliestTaken, string? author, bool firstOnly)
    {
        var floors = AncestorsAndSelf().ToArray();
        var nearestTaken = floors.Length;
        var candidates = new List<int>();
        for (var index = 0; index < floors.Length; index++)
        {
            var latest = await store.LatestAsync(floors[index].address, name, default).ConfigureAwait(false);
            if (latest is null)
            {
                continue;
            }

            if (taken.Contains(latest.Id))
            {
                // A single take observes the latest item and a bulk take reads the whole floor.
                nearestTaken = Math.Min(nearestTaken, index);
                continue;
            }

            // A later creation time proves a new latest item even before locating the taken floor.
            // Older creation times still need append order.
            if (firstOnly && IsUnseenVersion(latest, taken, author)
                && (taken.Count == 0 || latest.CreatedAt > earliestTaken))
            {
                yield return latest;
                yield break;
            }

            candidates.Add(index);
        }

        var histories = new List<(int Floor, IReadOnlyList<StoredFact> Records, int FirstTaken)>();
        foreach (var index in candidates)
        {
            var records = await store.AllAsync(floors[index].address, name, default).ConfigureAwait(false);
            var firstTaken = 0;
            while (firstTaken < records.Count && !taken.Contains(records[firstTaken].Id))
            {
                firstTaken++;
            }

            if (firstTaken < records.Count)
            {
                nearestTaken = Math.Min(nearestTaken, index);
            }

            histories.Add((index, records, firstTaken));
        }

        for (var index = histories.Count - 1; index >= 0; index--)
        {
            var (floor, records, firstTaken) = histories[index];
            var hasTaken = firstTaken < records.Count;
            var whollyNew = taken.Count == 0 || (nearestTaken < floors.Length && floor < nearestTaken);
            for (var position = hasTaken ? firstTaken + 1 : 0; position < records.Count; position++)
            {
                var record = records[position];
                if ((hasTaken || whollyNew || record.CreatedAt > earliestTaken) && IsUnseenVersion(record, taken, author))
                {
                    yield return record;
                }
            }
        }
    }

    private static bool IsUnseenVersion(StoredFact record, HashSet<Guid> taken, string? author) =>
        record.Author != author && !taken.Contains(record.Id);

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
        try
        {
            await home.CancelChangedDesksAsync(fact.Name).ConfigureAwait(false);
        }
        finally
        {
            home.SignalWatches();
        }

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

    private async Task CancelChangedDesksAsync(string name)
    {
        foreach (var reference in Volatile.Read(ref desks).Items)
        {
            if (reference.TryGetTarget(out var desk))
            {
                await desk.CancelIfChangedAsync(name).ConfigureAwait(false);
            }
        }

        foreach (var reference in Volatile.Read(ref children).Items.Values)
        {
            if (reference.TryGetTarget(out var child))
            {
                await child.CancelChangedDesksAsync(name).ConfigureAwait(false);
            }
        }
    }

    private void SignalWatches()
    {
        // Fan out the write so a watch never has to wait on an ancestor.
        Interlocked.Exchange(ref watchSignal, null)?.TrySetResult();
        foreach (var reference in Volatile.Read(ref children).Items.Values)
        {
            if (reference.TryGetTarget(out var child))
            {
                child.SignalWatches();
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

    private sealed class WatchRegistration(Scope root) : IDisposable
    {
        public void Dispose() => ImmutableInterlocked.TryRemove(ref root.activeWatches, this, out _);
    }

    private sealed record ChildCache(
        ImmutableDictionary<(string Name, string Key), WeakReference<Scope>> Items, int Generation);

    private sealed record DeskCache(ImmutableList<WeakReference<Desk>> Items, int Generation);

    private sealed record Description(Type? LivesOn, bool? Many, IReadOnlyList<string>? SeenBy);
}
