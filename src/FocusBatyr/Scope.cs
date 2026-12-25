using System.Collections.Immutable;
using System.Threading.Channels;

namespace FocusBatyr;

/// <summary>An opened floor with access to its ancestors' facts and descriptions.</summary>
public sealed partial class Scope
{
    private readonly Turn turn;
    private readonly Scope? parent;
    private readonly Type? floorType;
    private readonly ScopeAddress address;
    private readonly CancellationTokenSource cancellation;
    private readonly Dictionary<FloorAddress, Scope> children = [];
    private readonly Dictionary<string, Description> descriptions = [];
    private readonly Dictionary<string, Slot> slots = [];

    internal Scope(IFactStore? store)
    {
        turn = new Turn(store);
        address = ScopeAddress.Root;
        cancellation = new();
    }

    private Scope(Scope parent, Type type, string key)
    {
        this.parent = parent;
        turn = parent.turn;
        floorType = type;
        address = parent.address.Child(type.Name, key);
        cancellation = CancellationTokenSource.CreateLinkedTokenSource(parent.Token);
    }

    /// <summary>Occurs when a desk requests an allowed fact and the fact remains absent.</summary>
    public event Action<Desk, FactKey>? Missing;

    /// <summary>Gets the token canceled when this scope or one of its ancestors is canceled.</summary>
    public CancellationToken Token => cancellation.Token;

    /// <summary>Cancels this scope and the scopes and desks below it.</summary>
    public void Cancel() => cancellation.Cancel();

    /// <summary>Opens the floor identified by its type and key under this scope.</summary>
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

        var key = new FloorAddress(type.Name, floor.Key);
        lock (turn.Gate)
        {
            if (!children.TryGetValue(key, out var scope))
            {
                scope = new Scope(this, type, key.Key);
                children.Add(key, scope);
            }
            else if (scope.floorType != type)
            {
                throw new FocusException($"Floor name '{type.Name}' is already used by another type.");
            }

            return scope;
        }
    }

    /// <summary>Opens a desk with the facts visible to the specialist in ordinal name order.</summary>
    public Desk Desk(string who)
    {
        lock (turn.Gate)
        {
            turn.Started = true;
            var names = AncestorsAndSelf()
                .SelectMany(scope => scope.descriptions.Keys)
                .Distinct(StringComparer.Ordinal)
                .Where(name => Describe(name).SeenBy is { } seenBy &&
                    (seenBy.Contains(who) || seenBy.Contains(SeenByAttribute.Everyone)))
                .Order(StringComparer.Ordinal);
            return new Desk(this, who, names, auto: true);
        }
    }

    /// <summary>Opens a desk with facts in the supplied order.</summary>
    public Desk Desk(string who, params FactKey[] facts)
    {
        lock (turn.Gate)
        {
            var desk = new Desk(this, who, facts.Select(key => key.Name).Distinct(StringComparer.Ordinal), auto: false);
            desk.RegisterVisible(facts);
            turn.Started = true;
            return desk;
        }
    }

    /// <summary>Imports an existing version on this floor before the first desk opens.</summary>
    public void Import<T>(Fact<T> fact)
    {
        lock (turn.Gate)
        {
            EnsurePreparing();
            CheckFloor(fact.Name);
            Validate(fact);
            Publish(fact);
        }
    }

    /// <summary>Binds an existing version to load on the first explicit request on this floor or below.</summary>
    public void Import<T>(FactKey<T> key, Func<CancellationToken, Task<Fact<T>?>> load)
    {
        lock (turn.Gate)
        {
            EnsurePreparing();
            CheckFloor(key.Name);
            Register(key);
            var slot = GetSlot(key.Name);
            if (slot.Load is not null)
            {
                throw new FocusException($"Fact '{key.Name}' already has a loader on this floor.");
            }

            slot.Load = async () =>
            {
                var result = await load(Token).ConfigureAwait(false);
                if (result is not null)
                {
                    if (result.Name != key.Name)
                    {
                        throw new FocusException($"The loader for '{key.Name}' returned '{result.Name}'.");
                    }

                    Validate(result);
                }

                return result;
            };
            slot.Version++;
        }
    }

    private void EnsurePreparing()
    {
        if (turn.Started)
        {
            throw new FocusException("Inputs must be registered before the first desk opens.");
        }
    }

    private void CheckFloor(string name)
    {
        if (Describe(name).LivesOn is { } expected && expected != floorType)
        {
            throw new FocusException($"Fact '{name}' must be imported on '{expected.Name}'.");
        }
    }

    /// <summary>Reads the latest fact in memory on the nearest floor that has it.</summary>
    public Task<Fact<T>?> GetAsync<T>(FactKey<T>? key = null)
    {
        key ??= new FactKey<T>(typeof(T).Name);
        lock (turn.Gate)
        {
            Register(key);
            return Task.FromResult(Latest(key.Name)?.As<T>());
        }
    }

    /// <summary>Reads current facts in write order on each floor, starting with the farthest floor.</summary>
    public Task<IReadOnlyList<Fact<T>>> GetAllAsync<T>(FactKey<T>? key = null)
    {
        key ??= new FactKey<T>(typeof(T).Name);
        lock (turn.Gate)
        {
            Register(key);
            var many = Accumulates(key.Name);
            var facts = new List<Fact<T>>();
            foreach (var floor in VisibleFloors(key.Name).Reverse())
            {
                if (floor.slots.GetValueOrDefault(key.Name)?.Facts is { Count: > 0 } history)
                {
                    if (many)
                    {
                        facts.AddRange(history.Select(item => item.As<T>()));
                    }
                    else
                    {
                        facts.Add(history[^1].As<T>());
                    }
                }
            }

            return Task.FromResult<IReadOnlyList<Fact<T>>>(facts);
        }
    }

    /// <summary>Finds a version in memory on this floor or an ancestor, including superseded decisions.</summary>
    public Task<Fact?> FindAsync(Guid id) => Task.FromResult(Find(id));

    internal Fact? Find(Guid id)
    {
        lock (turn.Gate)
        {
            return turn.Versions.TryGetValue(id, out var entry) && AncestorsAndSelf().Contains(entry.Floor)
                ? entry.Fact : null;
        }
    }

    /// <summary>Declares a fact on this scope, inheriting settings left unspecified.</summary>
    public void Declare(string name, Type? livesOn = null, bool? many = null, IReadOnlyList<string>? seenBy = null)
    {
        lock (turn.Gate)
        {
            if (!descriptions.TryAdd(name, new Description(livesOn, many, seenBy?.ToImmutableArray())))
            {
                throw new FocusException($"Fact '{name}' is already described on this floor.");
            }
        }
    }

    /// <summary>Reports whether decisions for a fact accumulate in this scope.</summary>
    public bool Accumulates(FactKey fact) => Accumulates(fact.Name);

    internal bool Accumulates(string name)
    {
        lock (turn.Gate)
        {
            return Describe(name).Many == true;
        }
    }

    internal void Register(FactKey key)
    {
        lock (turn.Gate)
        {
            if (!turn.Types.TryAdd(key.Name, key.Type) && turn.Types[key.Name] != key.Type)
            {
                throw new FocusException($"Fact '{key.Name}' already has type '{turn.Types[key.Name].Name}'.");
            }
        }
    }

    internal void ReportMissing(Desk desk, FactKey key)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            scope.Missing?.Invoke(desk, key);
        }
    }

    internal long Version(string name)
    {
        lock (turn.Gate)
        {
            return AncestorsAndSelf().Sum(floor => floor.slots.GetValueOrDefault(name)?.Version ?? 0L);
        }
    }

    internal bool IsPending(string name)
    {
        lock (turn.Gate)
        {
            return Nearest(name)?.slots[name].Facts.Count == 0;
        }
    }

    private Scope? Nearest(string name) => AncestorsAndSelf().FirstOrDefault(floor =>
        floor.slots.TryGetValue(name, out var slot) && (slot.Facts.Count > 0 || slot.Load is not null));

    internal async Task<Fact?> ReadAsync(FactKey key, bool load, CancellationToken ct) =>
        (await ObserveAsync(key, load, ct).ConfigureAwait(false)).Fact;

    internal readonly record struct Observed(Fact? Fact, long Version);

    internal async Task<Observed> ObserveAsync(FactKey key, bool load, CancellationToken ct)
    {
        Register(key);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            Task pending;
            lock (turn.Gate)
            {
                var source = Nearest(key.Name);
                var slot = source?.slots[key.Name];
                if (!load || source is null || slot is null || slot.Facts.Count > 0)
                {
                    return new Observed(slot?.Facts.LastOrDefault(), Version(key.Name));
                }

                // Even a synchronous loader must not block another desk from canceling its wait.
                pending = slot.Pending ??= Task.Run(() => source.LoadAsync(key.Name, slot));
            }

            await pending.WaitAsync(ct).ConfigureAwait(false);
        }
    }

    private async Task LoadAsync(string name, Slot slot)
    {
        try
        {
            var fact = await slot.Load!().ConfigureAwait(false);
            Token.ThrowIfCancellationRequested();
            lock (turn.Gate)
            {
                if (fact is not null && slot.Facts.Count == 0)
                {
                    CheckFloor(name);
                    Publish(fact);
                }

                slot.Version++;
                slot.Load = null;
                if (slot.Facts.Count == 0)
                {
                    slot.Notify(name, null);
                }
            }
        }
        finally
        {
            lock (turn.Gate)
            {
                slot.Pending = null;
            }
        }
    }

    internal async Task WriteAsync<T>(Fact<T> fact, CancellationToken ct)
    {
        Scope home;
        lock (turn.Gate)
        {
            home = FindHome(fact.Name, Describe(fact.Name).LivesOn);
            Validate(fact);
        }

        ct.ThrowIfCancellationRequested();
        if (turn.Store is { } store)
        {
            await store.SaveAsync(home.address, fact, ct).ConfigureAwait(false);
        }

        lock (turn.Gate)
        {
            home.Publish(fact);
        }
    }

    private void Validate<T>(Fact<T> fact)
    {
        if (fact.Value is IFloor || typeof(IFloor).IsAssignableFrom(typeof(T)))
        {
            throw new FocusException("A floor value cannot be written as a fact.");
        }

        Register(new FactKey<T>(fact.Name));
    }

    private void Publish(Fact fact)
    {
        if (turn.Versions.TryGetValue(fact.Id, out var existing))
        {
            var previous = existing.Fact;
            if (existing.Floor != this || previous.Name != fact.Name || previous.Author != fact.Author
                || !previous.CreatedAt.EqualsExact(fact.CreatedAt) || !previous.SameValue(fact)
                || !previous.BasedOn.SequenceEqual(fact.BasedOn))
            {
                throw new FocusException($"Version '{fact.Id}' conflicts with a previous fact.");
            }

            return;
        }

        turn.Versions.Add(fact.Id, new Entry(this, fact));
        var slot = GetSlot(fact.Name);
        var opensSlot = slot.Facts.Count == 0 && slot.Load is not null;
        slot.Facts.Add(fact);
        slot.Version++;
        slot.Notify(fact.Name, opensSlot ? null : fact);
    }

    private Slot GetSlot(string name)
    {
        if (!slots.TryGetValue(name, out var slot))
        {
            slot = new Slot();
            slots.Add(name, slot);
        }

        return slot;
    }

    private Fact? Latest(string name) => Nearest(name)?.slots[name].Facts.LastOrDefault();

    private IEnumerable<Scope> VisibleFloors(string name) =>
        AncestorsAndSelf().TakeWhile(floor =>
            floor.slots.GetValueOrDefault(name) is not { Facts.Count: 0, Load: not null });

    internal IReadOnlyList<Fact> Current(string name)
    {
        lock (turn.Gate)
        {
            if (!Accumulates(name))
            {
                return Latest(name) is { } fact ? [fact] : [];
            }

            return VisibleFloors(name).Reverse()
                .SelectMany(floor => floor.slots.GetValueOrDefault(name)?.Facts ?? [])
                .ToArray();
        }
    }

    internal IReadOnlyList<Fact> Snapshot(string[] names)
    {
        lock (turn.Gate)
        {
            var facts = new List<Fact>();
            foreach (var name in names)
            {
                var current = Current(name);
                if (current.Count == 0)
                {
                    if (!IsPending(name))
                    {
                        facts.Add(Fact.EmptySlot(name));
                    }
                }
                else
                {
                    facts.AddRange(current);
                }
            }

            return facts;
        }
    }

    internal WatchRegistration Watch(string[] names)
    {
        lock (turn.Gate)
        {
            // Subscribe and seed the queue atomically so even a slow reader cannot miss an append.
            var watch = new WatchRegistration(this, names);
            foreach (var name in names)
            {
                foreach (var floor in AncestorsAndSelf())
                {
                    floor.GetSlot(name).Changed += watch.Receive;
                }

                watch.Receive(name, null);
            }

            return watch;
        }
    }

    internal sealed class WatchRegistration(Scope scope, string[] names) : IDisposable
    {
        private readonly Channel<Fact> queue = Channel.CreateUnbounded<Fact>();

        internal ChannelReader<Fact> Reader => queue.Reader;

        internal void Receive(string name, Fact? fact)
        {
            // A resolved loader can expose previously hidden versions from higher floors.
            if (fact is null)
            {
                foreach (var item in scope.Current(name))
                {
                    queue.Writer.TryWrite(item);
                }
            }
            else if (scope.Accumulates(name)
                ? scope.VisibleFloors(name).Contains(scope.turn.Versions[fact.Id].Floor)
                : scope.Latest(name) == fact)
            {
                queue.Writer.TryWrite(fact);
            }
        }

        public void Dispose()
        {
            lock (scope.turn.Gate)
            {
                foreach (var floor in scope.AncestorsAndSelf())
                {
                    foreach (var name in names)
                    {
                        floor.slots[name].Changed -= Receive;
                    }
                }
            }
        }
    }

    private sealed class Turn(IFactStore? store)
    {
        internal readonly Lock Gate = new();
        internal readonly IFactStore? Store = store;
        internal readonly Dictionary<Guid, Entry> Versions = [];
        internal readonly Dictionary<string, Type> Types = [];
        internal bool Started;
    }

    private sealed record Entry(Scope Floor, Fact Fact);

    private sealed class Slot
    {
        internal readonly List<Fact> Facts = [];
        internal long Version;
        internal Func<Task<Fact?>>? Load;
        internal Task? Pending;
        internal event Action<string, Fact?>? Changed;
        internal void Notify(string name, Fact? fact) => Changed?.Invoke(name, fact);
    }

    /// <summary>Checks for changes to direct inputs among the versions available in this turn.</summary>
    public Task<bool> IsOutdatedAsync(Fact fact)
    {
        lock (turn.Gate)
        {
            return Task.FromResult(Unseen(fact).Any());
        }
    }

    /// <summary>Reports replacements and later items from other authors using only this turn's memory.</summary>
    public Task<IReadOnlyList<Fact>> UnseenAsync(Fact fact)
    {
        lock (turn.Gate)
        {
            return Task.FromResult<IReadOnlyList<Fact>>(Unseen(fact).ToArray());
        }
    }

    private IEnumerable<Fact> Unseen(Fact fact)
    {
        foreach (var group in fact.BasedOn.GroupBy(input => input.Name))
        {
            var ids = group.Where(input => input.Id != Guid.Empty).Select(input => input.Id).ToHashSet();
            if (ids.Any(id => Find(id)?.Name != group.Key))
            {
                // An input missing from this turn is not evidence of a replacement.
                continue;
            }

            bool Changed(Fact item) => item.Author != fact.Author && !ids.Contains(item.Id);
            if (!Accumulates(group.Key))
            {
                if (Latest(group.Key) is { } latest && Changed(latest))
                {
                    yield return latest;
                }

                continue;
            }

            var floors = AncestorsAndSelf().ToArray();
            var earliest = ids.Select(id => turn.Versions[id].Fact.CreatedAt).DefaultIfEmpty().Min();
            var nearest = ids.Select(id => Array.IndexOf(floors, turn.Versions[id].Floor)).DefaultIfEmpty(floors.Length).Min();
            for (var i = floors.Length - 1; i >= 0; i--)
            {
                if (!floors[i].slots.TryGetValue(group.Key, out var slot))
                {
                    continue;
                }

                var first = slot.Facts.FindIndex(item => ids.Contains(item.Id));
                for (var index = first + 1; index < slot.Facts.Count; index++)
                {
                    var item = slot.Facts[index];
                    if ((first >= 0 || i < nearest || item.CreatedAt > earliest) && Changed(item))
                    {
                        yield return item;
                    }
                }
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
            if (scope.descriptions.TryGetValue(name, out var description))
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
