using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace FocusBatyr;

/// <summary>A specialist's list of available facts and the inputs and outputs of one call.</summary>
public sealed partial class Desk
{
    private readonly Scope scope;
    private readonly string[] names;
    private readonly HashSet<string> visibleNames;
    private readonly bool auto;
    private readonly CancellationTokenSource cancellation;
    private readonly Lock journal = new();
    private readonly HashSet<FactRef> recorded = [];
    private ImmutableList<FactRef> taken = [];
    private ImmutableList<Fact> written = [];

    internal Desk(Scope scope, string who, IEnumerable<string> names, bool auto)
    {
        this.scope = scope;
        Who = who;
        this.names = names.ToArray();
        visibleNames = this.names.ToHashSet(StringComparer.Ordinal);
        this.auto = auto;
        cancellation = CancellationTokenSource.CreateLinkedTokenSource(scope.Token);
        IndexDisplays();
    }

    /// <summary>Identifies this desk for its lifetime. Each new desk gets a new ID.</summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>Gets the specialist's name.</summary>
    public string Who { get; }

    /// <summary>Gets the token canceled when this desk or its scope is canceled.</summary>
    public CancellationToken Token => cancellation.Token;

    /// <summary>Gets the distinct versions and empty slots taken so far, in order of first use.</summary>
    public IReadOnlyList<FactRef> Taken => Volatile.Read(ref taken);

    /// <summary>Gets the decisions successfully written by this desk so far.</summary>
    public IReadOnlyList<Fact> Written => Volatile.Read(ref written);

    /// <summary>Cancels this desk.</summary>
    public void Cancel() => cancellation.Cancel();

    /// <summary>Reads one fact on the desk and records it as an input.</summary>
    public async Task<Fact<T>?> GetAsync<T>(FactKey<T>? key = null)
    {
        var fact = await TakeAsync(key ?? new FactKey<T>(typeof(T).Name)).ConfigureAwait(false);
        return fact?.As<T>();
    }

    internal void RegisterVisible(FactKey[] keys)
    {
        foreach (var key in keys)
        {
            if (!displayRules.TryGetValue(key.Name, out var rule) || rule.Key.Type != key.Type)
            {
                scope.Register(key);
            }
        }
    }

    private void EnsureVisible(string name)
    {
        if (!visibleNames.Contains(name))
        {
            throw new FocusException($"Fact '{name}' is not on the desk of '{Who}'.");
        }
    }

    private async Task<Fact?> TakeAsync(FactKey key)
    {
        EnsureVisible(key.Name);
        var fact = await scope.ReadAsync(key, true, Token).ConfigureAwait(false);
        if (fact is null)
        {
            scope.ReportMissing(this, key);
        }

        Record([fact?.Ref ?? new FactRef(Guid.Empty, key.Name)]);
        return fact;
    }

    private void Record(IEnumerable<FactRef> inputs)
    {
        lock (journal)
        {
            Volatile.Write(ref taken, taken.AddRange(inputs.Where(recorded.Add)));
        }
    }

    /// <summary>Reads visible values in desk order and records all observations, including empty slots.</summary>
    public Task<IReadOnlyList<Fact>> GetAllAsync()
    {
        Token.ThrowIfCancellationRequested();
        var facts = scope.Snapshot(names);
        Record(facts.Select(fact => fact.Ref));
        return Task.FromResult<IReadOnlyList<Fact>>(facts.Where(fact => fact.HasValue).ToArray());
    }

    /// <summary>Streams the facts not yet taken and follows their changes within this turn.</summary>
    /// <remarks>The watch survives desk cancellation. Canceling its scope ends the stream normally.</remarks>
    /// <param name="ct">A token that ends the stream with <see cref="OperationCanceledException"/>.</param>
    public async IAsyncEnumerable<Fact> ChangesAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        var inputs = Taken;
        var seen = inputs.Select(input => input.Id).ToHashSet();
        var shown = inputs.Where(input => scope.Find(input.Id)?.HasValue == true)
            .Select(input => input.Name).ToHashSet(StringComparer.Ordinal);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct, scope.Token);
        using var watch = scope.Watch(names);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (scope.Token.IsCancellationRequested)
            {
                yield break;
            }

            Fact fact;
            try
            {
                fact = await watch.Reader.ReadAsync(lifetime.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && scope.Token.IsCancellationRequested)
            {
                yield break;
            }

            if (!seen.Add(fact.Id))
            {
                continue;
            }

            if (fact.HasValue)
            {
                shown.Add(fact.Name);
            }
            else if (scope.Accumulates(fact.Name) || !shown.Remove(fact.Name))
            {
                continue;
            }

            yield return fact;
        }
    }

    /// <summary>Records a decision using the value type's fact name.</summary>
    public Task<Fact<T>> PutAsync<T>(T? value) => PutAsync(new FactKey<T>(typeof(T).Name), value);

    /// <summary>Records a decision under an explicit fact key.</summary>
    public async Task<Fact<T>> PutAsync<T>(FactKey<T> key, T? value)
    {
        Token.ThrowIfCancellationRequested();
        if (value is not null && OneOfValidation.NeedsValidation(value.GetType()))
        {
            await OneOfValidation.ValidateAsync(value, TakeLimitSourceAsync).ConfigureAwait(false);
        }

        var fact = new Fact<T>(Guid.NewGuid(), key.Name, value, Who, DateTimeOffset.UtcNow, Taken);
        await scope.WriteAsync(fact, Token).ConfigureAwait(false);
        ImmutableInterlocked.Update(ref written, static (items, item) => items.Add(item), fact);
        return fact;
    }

    private async Task<Fact> TakeLimitSourceAsync(Type source)
    {
        var fact = await TakeAsync(source).ConfigureAwait(false);
        return fact?.HasValue == true ? fact
            : throw new FocusException($"Fact '{source.Name}' has no value of that type on the desk of '{Who}'.");
    }
}
