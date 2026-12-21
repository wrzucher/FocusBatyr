namespace FocusBatyr;

/// <summary>An opened floor with access to its ancestors' facts and descriptions.</summary>
public sealed class Scope
{
    private readonly FactMemory memory;
    private readonly Scope? parent;
    private readonly Type? floorType;
    private readonly Dictionary<(Type Type, string Key), Scope> children = [];
    private readonly Dictionary<string, Description> descriptions = new(StringComparer.Ordinal);

    internal Scope()
    {
        memory = new FactMemory();
    }

    private Scope(Scope parent, IFloor floor)
    {
        this.parent = parent;
        memory = parent.memory;
        floorType = floor.GetType();
        var fact = new Fact(Guid.NewGuid(), floorType.Name, floor, null, DateTimeOffset.UtcNow, []);
        memory.Open(this, fact);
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
    public Task<Fact?> FindAsync(Guid id) => memory.FindAsync(id);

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

    internal bool Accumulates(string name) => Describe(name).Many == true;

    internal async Task<Fact?> ReadLatestAsync(string name)
    {
        foreach (var scope in AncestorsAndSelf())
        {
            var facts = await memory.LoadAsync(scope, name).ConfigureAwait(false);
            if (facts.Count > 0)
            {
                return facts[^1];
            }
        }

        return null;
    }

    internal async Task<IReadOnlyList<Fact>> ReadAllAsync(string name)
    {
        var facts = new List<Fact>();
        foreach (var scope in AncestorsAndSelf().Reverse())
        {
            var onFloor = await memory.LoadAsync(scope, name).ConfigureAwait(false);
            facts.AddRange(onFloor);
        }

        return facts;
    }

    internal async Task<Fact<T>> WriteAsync<T>(Fact<T> fact)
    {
        var description = Describe(fact.Name);
        var home = FindHome(fact.Name, description.LivesOn);
        await memory.SaveAsync(home, fact, description.Many == true).ConfigureAwait(false);
        return fact;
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
