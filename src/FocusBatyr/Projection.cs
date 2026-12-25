namespace FocusBatyr;

internal sealed class Projection<T>(Desk.Display display, string name, Fact rule) : IProjection<T>
{
    private readonly Dictionary<FactRef, Fact> common = [];
    private readonly Dictionary<FactRef, Fact> series = [];

    public CancellationToken Token => display.Owner.Token;

    public async Task<Fact<TSource>?> ReadAsync<TSource>(FactKey<TSource> key)
    {
        var source = await display.ReadAsync(key).ConfigureAwait(false);
        var input = source ?? Fact.EmptySlot(key.Name);
        lock (display.Gate)
        {
            common.TryAdd(input.Ref, input);
        }

        return source;
    }

    public async Task<IReadOnlyList<Fact<TSource>>> ReadManyAsync<TSource>(
        FactKey<TSource> key, IReadOnlyList<FactRef> selected)
    {
        await display.ReadAsync(key, single: false).ConfigureAwait(false);
        return Remember(selected.Select(reference => display.Selected(key, reference)).ToArray());
    }

    public async Task<IReadOnlyList<Fact<TSource>>> ReadAllAsync<TSource>(FactKey<TSource> key)
    {
        await display.ReadAsync(key, single: false).ConfigureAwait(false);
        var rows = display.Current(key);
        if (rows.Count == 0)
        {
            var empty = Fact.EmptySlot(key.Name);
            lock (display.Gate)
            {
                common.TryAdd(empty.Ref, empty);
                display.ObserveEmpty(empty.Ref);
            }
        }

        return Remember(rows);
    }

    private IReadOnlyList<Fact<TSource>> Remember<TSource>(IReadOnlyList<Fact<TSource>> rows)
    {
        lock (display.Gate)
        {
            foreach (var row in rows)
            {
                series.TryAdd(row.Ref, row);
            }
        }

        return rows;
    }

    public void Show(T value, params FactRef[] sources)
    {
        Token.ThrowIfCancellationRequested();
        lock (display.Gate)
        {
            var evidence = new List<Fact>(common.Values);
            var cited = false;
            foreach (var reference in sources)
            {
                if (series.TryGetValue(reference, out var item))
                {
                    evidence.Add(item);
                    cited = true;
                }
                else if (!common.ContainsKey(reference) || reference.Id == Guid.Empty)
                {
                    throw new FocusException($"Unobserved source for '{name}'.");
                }
            }

            if (series.Count > 0 && !cited)
            {
                throw new FocusException($"A row of '{name}' must cite a selected version.");
            }

            if (value is not null)
            {
                var inputs = evidence.DistinctBy(f => f.Ref).ToArray();
                display.Add(new Card<T>(display.Owner, name, value, rule,
                    [.. inputs.Where(f => f.Id != Guid.Empty)], [rule.Ref, .. inputs.Select(f => f.Ref)]));
            }
        }
    }
}
