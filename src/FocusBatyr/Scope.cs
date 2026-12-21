using System.Security.Cryptography;
using System.Text;

namespace FocusBatyr;

/// <summary>An opened floor with access to its ancestors' facts and descriptions.</summary>
public sealed class Scope
{
    private readonly FactMemory memory;
    private readonly Scope? parent;
    private readonly Type? floorType;
    private readonly CancellationTokenSource cancellation;
    private readonly Dictionary<(Type Type, string Key), Scope> children = [];
    private readonly Dictionary<string, Description> descriptions = new(StringComparer.Ordinal);
    private readonly HashSet<Desk> observingDesks = [];

    internal Scope(IFactStore store, IFactResolver? resolver)
    {
        memory = new FactMemory(store);
        Resolver = resolver;
        Path = string.Empty;
        cancellation = new CancellationTokenSource();
    }

    private Scope(Scope parent, IFloor floor)
    {
        this.parent = parent;
        memory = parent.memory;
        Resolver = parent.Resolver;
        floorType = floor.GetType();
        Path = FloorPath(parent.Path, floorType, floor.Key);
        cancellation = CancellationTokenSource.CreateLinkedTokenSource(parent.Token);
        var fact = new Fact(FloorId(Path), floorType.Name, floor, null, DateTimeOffset.UtcNow, []);
        memory.Open(this, fact);
    }

    /// <summary>Occurs when a desk requests an allowed fact and the fact remains absent.</summary>
    public event Action<Desk, FactKey>? Missing;

    /// <summary>Gets the token canceled when this scope or one of its ancestors is canceled.</summary>
    public CancellationToken Token => cancellation.Token;

    /// <summary>Cancels this scope and the scopes and desks below it.</summary>
    public void Cancel() => cancellation.Cancel();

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

        var key = (type, floor.Key);
        if (!children.TryGetValue(key, out var scope))
        {
            scope = new Scope(this, floor);
            children.Add(key, scope);
        }

        return scope;
    }

    /// <summary>Opens a desk with the facts visible to the specialist.</summary>
    /// <param name="who">The specialist's name.</param>
    /// <returns>The specialist's desk.</returns>
    public Desk Desk(string who)
    {
        var names = AncestorsAndSelf()
            .SelectMany(scope => scope.descriptions.Keys)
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
    public Task<Fact?> FindAsync(Guid id) => memory.FindAsync(id, default);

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
        if (!descriptions.TryAdd(name, new Description(livesOn, many, seenBy?.ToArray())))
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
            await memory.LoadAsync(scope, ct).ConfigureAwait(false);
        }
    }

    internal void Observe(Desk desk)
    {
        if (!desk.Token.IsCancellationRequested && observingDesks.Add(desk))
        {
            desk.Token.Register(() => observingDesks.Remove(desk));
        }
    }

    internal async Task<bool> InputsChangedAsync(IEnumerable<Fact> inputs, string? author)
    {
        foreach (var slot in inputs.GroupBy(input => input.Name, StringComparer.Ordinal))
        {
            var current = await ReadLatestAsync(slot.Key).ConfigureAwait(false);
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
        foreach (var scope in AncestorsAndSelf())
        {
            var facts = memory.OnFloor(scope, name);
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
            facts.AddRange(memory.OnFloor(scope, name));
        }

        return facts;
    }

    internal async Task<Fact<T>> WriteAsync<T>(Fact<T> fact, CancellationToken ct)
    {
        var description = Describe(fact.Name);
        var home = FindHome(fact.Name, description.LivesOn);
        await LoadAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        await memory.SaveAsync(home, fact, description.Many == true, ct).ConfigureAwait(false);
        await home.CancelChangedDesksAsync(fact.Name).ConfigureAwait(false);
        return fact;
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

    private async Task CancelChangedDesksAsync(string name)
    {
        foreach (var desk in observingDesks.ToArray())
        {
            await desk.CancelIfChangedAsync(name).ConfigureAwait(false);
        }

        foreach (var child in children.Values.ToArray())
        {
            await child.CancelChangedDesksAsync(name).ConfigureAwait(false);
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
