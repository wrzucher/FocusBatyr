using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace FocusBatyr;

/// <summary>A specialist's list of available facts and the inputs the specialist took.</summary>
public sealed class Desk
{
    private readonly Scope scope;
    private readonly string[] names;
    private readonly CancellationTokenSource cancellation = new();
    private ImmutableList<Fact> taken = ImmutableList<Fact>.Empty;
    private ImmutableDictionary<string, int> resolving = ImmutableDictionary.Create<string, int>(StringComparer.Ordinal);

    internal Desk(Scope scope, string who, IEnumerable<string> names)
    {
        this.scope = scope;
        Who = who;
        this.names = names.ToArray();
    }

    /// <summary>Identifies this desk for its lifetime. Each new desk gets a new ID.</summary>
    public Guid Id { get; } = Guid.NewGuid();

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
    public Task<Fact<T>?> GetAsync<T>(FactKey<T>? key = null)
    {
        FactKey requested = (FactKey?)key ?? (FactKey)typeof(T);
        return TakeAsync(requested, static fact => fact.As<T>());
    }

    private async Task<TFact?> TakeAsync<TFact>(FactKey requested, Func<Fact, TFact> convert)
        where TFact : Fact
    {
        var name = requested.Name;
        if (!names.Contains(name, StringComparer.Ordinal))
        {
            throw new FocusException($"Fact '{name}' is not on the desk of '{Who}'.");
        }

        var version = scope.ReadVersion();
        var fact = await scope.ReadLatestAsync(name, Token).ConfigureAwait(false);
        var resolver = fact is null ? scope.Resolver : null;
        if (resolver is not null)
        {
            ImmutableInterlocked.Update(ref resolving, (pending, slot) => pending.SetItem(slot, pending.GetValueOrDefault(slot) + 1), name);
        }

        TFact? typed;
        try
        {
            if (resolver is not null)
            {
                await resolver.ResolveAsync(scope, requested, Token).ConfigureAwait(false);
                fact = await scope.ReadLatestAsync(name, Token).ConfigureAwait(false);
            }

            typed = fact is null ? null : convert(fact);
            if (typed is null)
            {
                scope.ReportMissing(this, requested);
            }

            var observation = typed?.WithoutInputs() ?? Fact.EmptySlot(name);
            ImmutableInterlocked.Update(ref taken, (inputs, input) =>
                inputs.RemoveAll(previous => previous.Name == input.Name).Add(input), observation);
        }
        finally
        {
            if (resolver is not null)
            {
                ImmutableInterlocked.Update(ref resolving, (pending, slot) =>
                    pending[slot] == 1 ? pending.Remove(slot) : pending.SetItem(slot, pending[slot] - 1), name);
            }
        }

        if (version != scope.ReadVersion())
        {
            await CancelIfChangedAsync(name).ConfigureAwait(false);
        }

        return typed;
    }

    /// <summary>Reads visible values in desk order and records the facts taken in the same order.</summary>
    /// <returns>The taken facts that have non-null values.</returns>
    public async Task<IReadOnlyList<Fact>> GetAllAsync()
    {
        var version = scope.ReadVersion();
        var facts = await ReadDeskAsync(Token).ConfigureAwait(false);
        var observations = facts.Select(fact => fact.WithoutInputs()).ToImmutableList();
        ImmutableInterlocked.Update(ref taken, (_, inputs) => inputs, observations);
        if (version != scope.ReadVersion())
        {
            await CancelIfChangedAsync().ConfigureAwait(false);
        }

        return facts.Where(fact => fact.Value is not null).ToArray();
    }

    /// <summary>Streams the cards not yet taken and follows their changes within this process.</summary>
    /// <remarks>The watch survives desk cancellation. Canceling its scope ends the stream normally.</remarks>
    /// <param name="ct">A token that ends the stream with <see cref="OperationCanceledException"/>.</param>
    /// <returns>The cards in desk order on each read, including withdrawals of known cards.</returns>
    public async IAsyncEnumerable<Fact> ChangesAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        using var watch = scope.KeepWatchAlive(this);
        var inputs = Volatile.Read(ref taken);
        var seen = inputs.Select(fact => fact.Id).ToHashSet();
        var shown = inputs.Where(fact => fact.Value is not null).Select(fact => fact.Name).ToHashSet(StringComparer.Ordinal);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct, scope.Token);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (scope.Token.IsCancellationRequested)
            {
                yield break;
            }

            // A write that overlaps the read must trigger another pass.
            var changed = scope.NextWatchChange();
            IReadOnlyList<Fact> cards;
            try
            {
                cards = await ReadDeskAsync(lifetime.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && scope.Token.IsCancellationRequested)
            {
                yield break;
            }

            foreach (var card in cards)
            {
                ct.ThrowIfCancellationRequested();
                if (scope.Token.IsCancellationRequested)
                {
                    yield break;
                }

                if (card.Id == Guid.Empty || !seen.Add(card.Id))
                {
                    continue;
                }

                if (card.Value is null)
                {
                    if (scope.Accumulates(card.Name) || !shown.Remove(card.Name))
                    {
                        continue;
                    }
                }
                else
                {
                    shown.Add(card.Name);
                }

                yield return card;
            }

            try
            {
                await changed.WaitAsync(lifetime.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && scope.Token.IsCancellationRequested)
            {
                yield break;
            }
        }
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

    internal async Task CancelIfChangedAsync(string? name = null)
    {
        if (Token.IsCancellationRequested)
        {
            return;
        }

        var pending = Volatile.Read(ref resolving);
        var inputs = Volatile.Read(ref taken).Where(input => (name is null || input.Name == name) && !pending.ContainsKey(input.Name));
        if (await scope.HasUnseenAsync(inputs, Who).ConfigureAwait(false))
        {
            Cancel();
        }
    }

    private async Task<IReadOnlyList<Fact>> ReadDeskAsync(CancellationToken ct)
    {
        var facts = new List<Fact>();
        foreach (var name in names)
        {
            if (scope.Accumulates(name))
            {
                var accumulated = await scope.ReadAllAsync(name, accumulates: true, ct).ConfigureAwait(false);
                if (accumulated.Count > 0)
                {
                    facts.AddRange(accumulated);
                    continue;
                }
            }
            else if (await scope.ReadLatestAsync(name, ct).ConfigureAwait(false) is { } fact)
            {
                facts.Add(fact);
                continue;
            }

            facts.Add(Fact.EmptySlot(name));
        }

        return facts;
    }

    private Task<Fact<T>> WriteAsync<T>(string name, T? value)
    {
        Token.ThrowIfCancellationRequested();
        return value is not null && OneOfValidation.NeedsValidation(value.GetType())
            ? ValidateAndWriteAsync(name, value)
            : SaveAsync(name, value, Volatile.Read(ref taken));
    }

    private async Task<Fact<T>> ValidateAndWriteAsync<T>(string name, T value)
    {
        var sources = await OneOfValidation.ValidateAsync(value!, TakeLimitSourceAsync).ConfigureAwait(false);
        Token.ThrowIfCancellationRequested();
        var inputs = Volatile.Read(ref taken);
        foreach (var source in sources)
        {
            if (!inputs.Any(input => input.Name == source.Name && input.Id == source.Id))
            {
                inputs = inputs.RemoveAll(input => input.Name == source.Name).Add(source.WithoutInputs());
            }
        }

        return await SaveAsync(name, value, inputs).ConfigureAwait(false);
    }

    private async Task<Fact> TakeLimitSourceAsync(Type source)
    {
        var fact = await TakeAsync((FactKey)source, static input => input).ConfigureAwait(false);
        if (fact?.Value is { } value && source.IsInstanceOfType(value))
        {
            return fact;
        }

        throw new FocusException($"Fact '{source.Name}' has no value of that type on the desk of '{Who}'.");
    }

    private Task<Fact<T>> SaveAsync<T>(string name, T? value, IReadOnlyList<Fact> inputs)
    {
        var fact = new Fact<T>(Guid.NewGuid(), name, value, Who, DateTimeOffset.UtcNow, inputs);
        return scope.WriteAsync(fact, Token);
    }
}
