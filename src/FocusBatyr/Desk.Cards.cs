using System.Collections.Concurrent;

namespace FocusBatyr;

public sealed partial class Desk
{
    private readonly Dictionary<string, Scope.DisplayRule> displayRules = [];
    private readonly ConcurrentDictionary<string, Display> displayed = new();

    private void IndexDisplays()
    {
        foreach (var rule in scope.Displays().Where(d => d.Who == Who))
        {
            displayRules.TryAdd(rule.Key.Name, rule);
        }
    }

    /// <summary>Browses all visible cards from memory in desk order without recording inputs.</summary>
    public async Task<IReadOnlyList<Card>> PeekCardsAsync()
    {
        var cards = new List<Card>();
        IEnumerable<string> visible = auto
            ? names.Concat(displayRules.Keys).Distinct().Order(StringComparer.Ordinal)
            : names;
        foreach (var name in visible)
        {
            cards.AddRange(await CardsAsync(name, null, false).ConfigureAwait(false));
        }

        return cards;
    }

    /// <summary>Browses the rows of one display from memory without recording inputs.</summary>
    public async Task<IReadOnlyList<Card<T>>> PeekCardsAsync<T>(FactKey<T> key) =>
        (await CardsAsync(key.Name, key, false).ConfigureAwait(false)).Cast<Card<T>>().ToArray();

    /// <summary>Loads requested inputs and browses the resulting rows without taking any.</summary>
    public async Task<IReadOnlyList<Card<T>>> OpenCardsAsync<T>(FactKey<T> key) =>
        (await CardsAsync(key.Name, key, true).ConfigureAwait(false)).Cast<Card<T>>().ToArray();

    /// <summary>Records a card from this desk using the exact versions originally shown.</summary>
    public void Take(Card card)
    {
        Token.ThrowIfCancellationRequested();
        if (card.Owner != Id)
        {
            throw new FocusException($"Card '{card.Name}' belongs to another desk.");
        }

        Record(card.Inputs);
    }

    /// <summary>Opens and takes a single card, loading requested inputs on demand.</summary>
    /// <returns>Null for an empty display. A display with multiple rows requires explicit selection.</returns>
    public async Task<Card<T>?> GetCardAsync<T>(FactKey<T> key)
    {
        var cards = await CardsAsync(key.Name, key, true, takeEmpty: true).ConfigureAwait(false);
        if (cards.Count > 1)
        {
            throw new FocusException($"Display '{key.Name}' requires a row selection.");
        }

        if (cards.Count == 0)
        {
            return null;
        }

        var card = (Card<T>)cards[0];
        Take(card);
        return card;
    }

    private async Task<IReadOnlyList<Card>> CardsAsync(string name, FactKey? key, bool load, bool takeEmpty = false)
    {
        Token.ThrowIfCancellationRequested();
        var rule = displayRules.GetValueOrDefault(name);
        if (!auto || rule is null)
        {
            EnsureVisible(name);
        }

        if (rule is null)
        {
            if (key is not null)
            {
                await scope.ReadAsync(key, load, Token).ConfigureAwait(false);
            }

            var current = scope.Current(name);
            var direct = current.Where(f => f.HasValue).Select(f => f.AsCard(this)).ToArray();
            if (takeEmpty && direct.Length == 0)
            {
                if (current.Count == 0 && key is not null)
                {
                    scope.ReportMissing(this, key);
                }

                Record(current.Select(f => f.Ref).DefaultIfEmpty(new FactRef(Guid.Empty, name)));
            }

            return direct;
        }

        if (key is not null && key.Type != rule.Key.Type)
        {
            throw new FocusException($"Wrong value type for display '{name}'.");
        }

        if (displayed.TryGetValue(name, out var previous) && previous.IsCurrent)
        {
            return previous.Result(takeEmpty);
        }

        var display = new Display(this, load);
        try
        {
            await rule.Build(display).ConfigureAwait(false);
        }
        catch (Exception) when (display.Pending && !Token.IsCancellationRequested)
        {
            return [];
        }

        Token.ThrowIfCancellationRequested();
        if (display.Pending)
        {
            return [];
        }

        display.Complete();
        displayed[name] = display;
        return display.Result(takeEmpty);
    }

    private sealed class PendingInput : Exception;

    internal sealed class Display(Desk desk, bool load)
    {
        private readonly Dictionary<string, long> versions = [];
        internal Desk Owner => desk;
        internal bool Pending { get; private set; }
        private readonly List<Card> rows = [];
        private readonly List<FactRef> observed = [];
        private bool complete;

        internal Lock Gate { get; } = new();

        internal void Complete()
        {
            lock (Gate)
            {
                complete = true;
            }
        }

        internal IReadOnlyList<Card> Result(bool takeEmpty)
        {
            if (takeEmpty && rows.Count == 0)
            {
                desk.Record(observed);
            }

            return rows;
        }

        internal void ObserveEmpty(FactRef slot)
        {
            lock (Gate)
            {
                observed.Add(slot);
            }
        }

        internal void Add(Card card)
        {
            if (complete)
            {
                throw new FocusException("This display is complete.");
            }

            rows.Add(card);
        }

        internal IReadOnlyList<Fact<T>> Current<T>(FactKey<T> key) =>
            desk.scope.Current(key.Name).Select(f => f.As<T>()).ToArray();

        internal bool IsCurrent => versions.All(entry => desk.scope.Version(entry.Key) == entry.Value);

        internal async Task<Fact<T>?> ReadAsync<T>(FactKey<T> key, bool single = true)
        {
            desk.EnsureVisible(key.Name);

            if (!load && desk.scope.IsPending(key.Name))
            {
                Pending = true;
                throw new PendingInput();
            }

            var observation = await desk.scope.ObserveAsync(key, load, desk.Token).ConfigureAwait(false);
            lock (Gate)
            {
                if (complete)
                {
                    throw new FocusException("This display is complete.");
                }

                versions.TryAdd(key.Name, observation.Version);
                if (single)
                {
                    observed.Add(observation.Fact?.Ref ?? new FactRef(Guid.Empty, key.Name));
                }
            }

            return observation.Fact?.As<T>();
        }

        internal Fact<T> Selected<T>(FactKey<T> key, FactRef reference)
        {
            if (reference.Name != key.Name || desk.scope.Find(reference.Id) is not { } fact || fact.Ref != reference)
            {
                throw new FocusException($"Unavailable selection for '{key.Name}'.");
            }

            return fact.As<T>();
        }
    }
}
