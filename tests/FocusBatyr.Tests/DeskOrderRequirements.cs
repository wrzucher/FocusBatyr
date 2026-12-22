using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeskOrderRequirements
{
    /// <summary>
    /// V7. `Desk.GetAllAsync` returns facts in ordinal name order on an automatic desk and in the supplied name
    /// order on an explicit desk. Decisions of one accumulating name keep their write order within a floor, and
    /// `Fact.BasedOn` retains the same order.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task Automatic_and_explicit_desks_preserve_card_and_input_order()
    {
        // The stock reviewer has 24 named inventory cards and two buyer messages.
        const string reviewer = "stock-reviewer";
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var keys = Enumerable.Range(0, 12)
            .SelectMany(number => new[] { new FactKey<string>($"stock-{number:D2}"), new FactKey<string>($"Stock-{number:D2}") })
            .ToArray();
        var manager = turn.Desk(Roles.Manager);
        var saved = new List<Fact>();
        foreach (var key in keys)
        {
            turn.Declare(key.Name, seenBy: [reviewer]);
            saved.Add(await manager.PutAsync(key, key.Name));
        }

        var buyer = turn.Desk(Roles.Customer);
        saved.Add(await buyer.PutAsync(new Message("I'd like to see the hatchback.")));
        saved.Add(await buyer.PutAsync(new Message("Can I book a test drive?")));

        // The reviewer takes an automatic desk and an explicitly ordered one.
        var automatic = turn.Desk(reviewer);
        var automaticCards = await automatic.GetAllAsync();
        var automaticReview = await automatic.PutAsync(new Review("Automatic stock review."));

        var listed = keys.Reverse().Cast<FactKey>().ToList();
        listed.Insert(5, typeof(Message));
        var manual = turn.Desk(reviewer, [.. listed]);
        var manualCards = await manual.GetAllAsync();
        var manualReview = await manual.PutAsync(new Review("Ordered stock review."));

        // The review records the same card sequence its desk showed.
        var automaticOrder = saved.OrderBy(fact => fact.Name, StringComparer.Ordinal).Select(fact => fact.Id);
        var manualOrder = listed.SelectMany(key => saved.Where(fact => fact.Name == key.Name)).Select(fact => fact.Id);
        Assert.Equal(automaticOrder, automaticCards.Select(fact => fact.Id));
        Assert.Equal(automaticOrder, automaticReview.BasedOn.Select(fact => fact.Id));
        Assert.Equal(manualOrder, manualCards.Select(fact => fact.Id));
        Assert.Equal(manualOrder, manualReview.BasedOn.Select(fact => fact.Id));
    }
}
