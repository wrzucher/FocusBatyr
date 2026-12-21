namespace FocusBatyr;

/// <summary>A specialist's list of available facts and the inputs the specialist took.</summary>
public sealed class Desk
{
    private readonly Scope scope;
    private readonly string[] names;
    private readonly List<Fact> taken = [];
    private readonly CancellationTokenSource cancellation;
    private string? resolving;

    internal Desk(Scope scope, string who, IEnumerable<string> names)
    {
        this.scope = scope;
        Who = who;
        this.names = names.ToArray();
        cancellation = CancellationTokenSource.CreateLinkedTokenSource(scope.Token);
    }

    /// <summary>Gets the specialist's name.</summary>
    public string Who { get; }

    /// <summary>Gets the token canceled when this desk or its scope is canceled, or another specialist changes a taken input.</summary>
    public CancellationToken Token => cancellation.Token;

    /// <summary>Cancels this desk.</summary>
    public void Cancel() => cancellation.Cancel();

    /// <summary>Reads one fact on the desk and records it as an input.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="key">The named fact key, when reading by name.</param>
    /// <returns>The current fact or null if it is absent.</returns>
    public async Task<Fact<T>?> GetAsync<T>(FactKey<T>? key = null)
    {
        FactKey requested = (FactKey?)key ?? (FactKey)typeof(T);
        var name = requested.Name;
        if (!names.Contains(name, StringComparer.Ordinal))
        {
            throw new FocusException($"Fact '{name}' is not on the desk of '{Who}'.");
        }

        var fact = await scope.ReadLatestAsync(name, Token).ConfigureAwait(false);
        if (fact is null && scope.Resolver is { } resolver)
        {
            resolving = name;
            try
            {
                await resolver.ResolveAsync(scope, requested, Token).ConfigureAwait(false);
                fact = await scope.ReadLatestAsync(name, Token).ConfigureAwait(false);
            }
            finally
            {
                resolving = null;
            }
        }

        var typed = fact?.As<T>();
        if (typed is null)
        {
            scope.ReportMissing(this, requested);
        }

        taken.RemoveAll(input => input.Name == name);
        taken.Add((Fact?)typed ?? Fact.EmptySlot(name));
        scope.Observe(this);
        return typed;
    }

    /// <summary>Reads all visible values and records the facts taken from the desk.</summary>
    /// <returns>The taken facts that have non-null values.</returns>
    public async Task<IReadOnlyList<Fact>> GetAllAsync()
    {
        await scope.LoadAsync(Token).ConfigureAwait(false);
        var facts = new List<Fact>();
        foreach (var name in names)
        {
            facts.AddRange(await ReadSlotAsync(name).ConfigureAwait(false));
        }

        taken.Clear();
        taken.AddRange(facts);
        if (taken.Count > 0)
        {
            scope.Observe(this);
        }

        return facts.Where(fact => fact.Value is not null).ToArray();
    }

    /// <summary>Records a decision using the value type's fact name.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The decision value, including null to record an empty decision.</param>
    /// <returns>The new fact.</returns>
    public Task<Fact<T>> PutAsync<T>(T? value) => WriteAsync(typeof(T).Name, value);

    /// <summary>Records a decision under an explicit fact key.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="key">The fact key.</param>
    /// <param name="value">The decision value, including null to record an empty decision.</param>
    /// <returns>The new fact.</returns>
    public Task<Fact<T>> PutAsync<T>(FactKey<T> key, T? value) => WriteAsync(key.Name, value);

    internal async Task CancelIfChangedAsync(string name)
    {
        if (resolving != name && !Token.IsCancellationRequested &&
            await scope.InputsChangedAsync(taken.Where(input => input.Name == name), Who).ConfigureAwait(false))
        {
            Cancel();
        }
    }

    private async Task<IReadOnlyList<Fact>> ReadSlotAsync(string name)
    {
        if (scope.Accumulates(name))
        {
            var facts = await scope.ReadAllAsync(name, Token).ConfigureAwait(false);
            return facts.Count > 0 ? facts : [Fact.EmptySlot(name)];
        }

        var fact = await scope.ReadLatestAsync(name, Token).ConfigureAwait(false);
        return [fact ?? Fact.EmptySlot(name)];
    }

    private Task<Fact<T>> WriteAsync<T>(string name, T? value)
    {
        Token.ThrowIfCancellationRequested();
        var fact = new Fact<T>(Guid.NewGuid(), name, value, Who, DateTimeOffset.UtcNow, Array.AsReadOnly(taken.ToArray()));
        return scope.WriteAsync(fact, Token);
    }
}
