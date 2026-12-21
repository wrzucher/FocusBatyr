namespace FocusBatyr;

/// <summary>A specialist's list of available facts and the inputs the specialist took.</summary>
public sealed class Desk
{
    private readonly Scope scope;
    private readonly string[] names;
    private readonly List<Fact> taken = [];

    internal Desk(Scope scope, string who, IEnumerable<string> names)
    {
        this.scope = scope;
        Who = who;
        this.names = names.ToArray();
    }

    /// <summary>Gets the specialist's name.</summary>
    public string Who { get; }

    /// <summary>Reads one fact on the desk and records it as an input.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="key">The named fact key, when reading by name.</param>
    /// <returns>The current fact or null if it is absent.</returns>
    public async Task<Fact<T>?> GetAsync<T>(FactKey<T>? key = null)
    {
        var name = key?.Name ?? typeof(T).Name;
        if (!names.Contains(name, StringComparer.Ordinal))
        {
            throw new FocusException($"Fact '{name}' is not on the desk of '{Who}'.");
        }

        var fact = await scope.GetAsync(key).ConfigureAwait(false);
        taken.RemoveAll(input => input.Name == name);
        if (fact is not null)
        {
            taken.Add(fact);
        }

        return fact;
    }

    /// <summary>Reads all visible values and records the facts taken from the desk.</summary>
    /// <returns>The taken facts that have non-null values.</returns>
    public async Task<IReadOnlyList<Fact>> GetAllAsync()
    {
        var facts = new List<Fact>();
        foreach (var name in names)
        {
            if (scope.Accumulates(name))
            {
                facts.AddRange(await scope.ReadAllAsync(name).ConfigureAwait(false));
            }
            else if (await scope.ReadLatestAsync(name).ConfigureAwait(false) is { } fact)
            {
                facts.Add(fact);
            }
        }

        taken.Clear();
        taken.AddRange(facts);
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

    private Task<Fact<T>> WriteAsync<T>(string name, T? value)
    {
        var fact = new Fact<T>(Guid.NewGuid(), name, value, Who, DateTimeOffset.UtcNow, Array.AsReadOnly(taken.ToArray()));
        return scope.WriteAsync(fact);
    }
}
