namespace FocusBatyr;

public sealed partial class Scope
{
    private readonly List<DisplayRule> displays = [];

    /// <summary>Registers a named display for a specialist on this floor and its descendants during preparation.</summary>
    /// <remarks>The rule and every source must be visible to the receiving desk.</remarks>
    public void Project<TRule, T>(
        string who, FactKey<T> card, FactKey<TRule> rule,
        Func<TRule, IProjection<T>, Task> build)
    {
        lock (turn.Gate)
        {
            EnsurePreparing();
            if (displays.Any(d => d.Key.Name == card.Name && d.Who == who) ||
                Displays().Any(d => d.Key.Name == card.Name && d.Who == who && d.Key.Type != card.Type))
            {
                throw new FocusException($"Conflicting display '{card.Name}' for '{who}'.");
            }

            displays.Add(new DisplayRule(who, card, async display =>
            {
                var version = await display.ReadAsync(rule).ConfigureAwait(false);
                if (version is { Value: { } value })
                {
                    await build(value, new Projection<T>(display, card.Name, version)).ConfigureAwait(false);
                }
            }));
        }
    }

    internal IEnumerable<DisplayRule> Displays()
    {
        for (Scope? floor = this; floor is not null; floor = floor.parent)
        {
            foreach (var display in floor.displays)
            {
                yield return display;
            }
        }
    }

    internal sealed record DisplayRule(string Who, FactKey Key, Func<Desk.Display, Task> Build);
}
