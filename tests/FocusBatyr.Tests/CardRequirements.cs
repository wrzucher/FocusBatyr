using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class CardRequirements
{
    private const string Clerk = "clerk";
    private static readonly FactKey<string> Label = new();
    private static readonly FactKey<string> Caption = new();
    private static readonly FactKey<string> Pattern = new();
    private static readonly FactKey<string> Stock = new();
    private static readonly FactKey<string> Discount = new();
    private static readonly FactKey<FactRef[]> Selection = new();
    private static readonly FactKey<string> Notes = DealerFacts.Journal;

    private static Fact<T> Version<T>(FactKey<T> key, T value) =>
        Fact<T>.Restore(new FactRef(Guid.NewGuid(), key.Name), value, "catalog", DateTimeOffset.UtcNow, []);

    private static async Task Print(string prefix, IProjection<string> view)
    {
        var stock = await view.ReadAsync(Stock);
        view.Show(prefix + stock?.Value);
    }

    /// <summary>R1. `Desk.PeekCardsAsync` shows visible facts directly in desk order with their typed values, one source each and no rule. Peeking takes nothing.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PeekCardsAsync))]
    public async Task A_direct_display_shows_visible_facts_without_taking_them()
    {
        // The clerk can see the quantity and the shelf label.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var quantity = new FactKey<int>("Quantity");
        var shelf = Version(Label, "north");
        var boxes = Version(quantity, 7);
        turn.Import(shelf);
        turn.Import(boxes);
        turn.Import(Version(Discount, "staff"));
        var desk = turn.Desk(Clerk, quantity, Label);

        // Browse the shelf.
        var cards = await desk.PeekCardsAsync();

        // The order follows the desk and the staff discount stays private.
        Assert.Equal(7, Assert.IsType<Card<int>>(cards[0]).Value);
        Assert.Equal("north", Assert.IsType<Card<string>>(cards[1]).Value);
        Assert.Equal(new Fact[] { boxes, shelf }, cards.Select(card => Assert.Single(card.Sources)));
        Assert.All(cards, card => Assert.Null(card.Projection));
        Assert.Empty(desk.Taken);
    }

    /// <summary>R2. `Desk.Take` records the exact sources and rule shown on this desk even after a new version arrives. It rejects a card from another desk.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Take))]
    public async Task Only_the_original_desk_can_take_a_previous_display()
    {
        // Preview a label before the next shipment.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stock = Version(Stock, "4");
        var pattern = Version(Pattern, "boxes ");
        turn.Import(stock);
        turn.Import(pattern);
        turn.Project(Clerk, Label, Pattern, Print);
        var desk = turn.Desk(Clerk, Label, Stock, Pattern);
        var card = Assert.Single(await desk.PeekCardsAsync(Label));

        // A second clerk updates both inputs.
        var other = turn.Desk(Clerk, Label, Stock, Pattern);
        await other.PutAsync(Stock, "9");
        await other.PutAsync(Pattern, "total ");
        desk.Take(card);
        var decision = await desk.PutAsync(Caption, card.Value);

        // The decision keeps the original display.
        Assert.Same(pattern, card.Projection);
        Assert.Same(stock, Assert.Single(card.Sources));
        Assert.Equal("boxes 4", decision.Value);
        Assert.Equal(2, decision.BasedOn.Count);
        Assert.Contains(stock.Ref, decision.BasedOn);
        Assert.Contains(pattern.Ref, decision.BasedOn);
        Assert.Throws<FocusException>(() => other.Take(card));
        Assert.Empty(other.Taken);
    }

    /// <summary>R3. `Desk.GetCardAsync` takes a single card. It records the observations behind an empty result and rejects multiple results without taking any of them.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetCardAsync))]
    public async Task A_single_request_takes_only_an_unambiguous_result()
    {
        // Two lines are available in the journal.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Import(Version(Notes, "north"));
        turn.Import(Version(Notes, "south"));
        var stock = Version(Stock, "full");
        turn.Import(stock);
        var desk = turn.Desk(Clerk, Notes, Label, Stock);

        // Request a missing label, a series and a single fact.
        Assert.Null(await desk.GetCardAsync(Label));
        await Assert.ThrowsAsync<FocusException>(() => desk.GetCardAsync(Notes));
        var card = await desk.GetCardAsync(Stock);

        // The missing label is recorded alongside the stock.
        Assert.Equal("full", card?.Value);
        Assert.Equal(new[] { new FactRef(Guid.Empty, Label.Name), stock.Ref }, desk.Taken);
    }

    /// <summary>R4. `IProjection.ReadAsync` tracks both an absent slot and a withdrawal. Only real versions appear in sources, and taking the card records both observations.</summary>
    [FactAttribute]
    [Requirement<IProjection<string>>(nameof(IProjection<string>.ReadAsync))]
    public async Task An_empty_slot_and_a_withdrawal_remain_distinct()
    {
        // The discount is unknown and stock was withdrawn.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Import(Version(Pattern, "pending"));
        turn.Project(Clerk, Label, Pattern, async (rule, view) =>
        {
            await view.ReadAsync(Discount);
            await view.ReadAsync(Stock);
            view.Show(rule);
        });
        var withdrawal = await turn.Desk("warehouse").PutAsync(Stock, null);

        // The clerk takes the pending label.
        var desk = turn.Desk(Clerk, Label, Discount, Stock, Pattern);
        var card = await desk.GetCardAsync(Label);

        // The missing discount has no fabricated value.
        Assert.Same(withdrawal, Assert.Single(card!.Sources));
        Assert.Contains(withdrawal.Ref, desk.Taken);
        Assert.Contains(new FactRef(Guid.Empty, Discount.Name), desk.Taken);
    }

    /// <summary>R5. `Desk.PeekCardsAsync` hides incomplete cards without loading inputs. Opening a card explicitly loads only the inputs its rule reads.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PeekCardsAsync))]
    public async Task Only_opening_a_label_loads_its_requested_stock()
    {
        // Stock is available on demand.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var reads = 0;
        turn.Import(Version(Pattern, "boxes "));
        turn.Import(Stock, _ =>
        {
            reads++;
            return Task.FromResult<Fact<string>?>(Version(Stock, "8"));
        });
        turn.Import(Discount, _ => throw new InvalidOperationException());
        turn.Project(Clerk, Label, Pattern, Print);
        var desk = turn.Desk(Clerk, Label, Stock, Discount, Pattern);

        // Browse both displays before opening the label.
        Assert.Empty(await desk.PeekCardsAsync(Label));
        Assert.DoesNotContain(await desk.PeekCardsAsync(), card => card.Name == Label.Name);
        Assert.Equal(0, reads);
        var label = await desk.GetCardAsync(Label);

        // The clerk sees a complete label after one lookup.
        Assert.Equal("boxes 8", label?.Value);
        Assert.Equal(1, reads);
    }

    /// <summary>R6. `IProjection.ReadManyAsync` preserves selection order. Taking three rows from twenty records only those versions and their shared rule.</summary>
    [FactAttribute]
    [Requirement<IProjection<string>>(nameof(IProjection<string>.ReadManyAsync))]
    public async Task Only_selected_journal_entries_become_inputs()
    {
        // Pick three entries in reading order.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var notes = Enumerable.Range(1, 20).Select(i => Version(Notes, $"line {i}")).ToArray();
        foreach (var note in notes)
        {
            turn.Import(note);
        }

        FactRef[] selected = [notes[17].Ref, notes[0].Ref, notes[4].Ref];
        var rule = Version(Selection, selected);
        turn.Import(rule);
        turn.Project(Clerk, Label, Selection, async (pick, view) =>
        {
            foreach (var note in await view.ReadManyAsync(Notes, pick))
            {
                view.Show(note.Value!, note.Ref);
            }
        });

        // Take each displayed entry.
        var desk = turn.Desk(Clerk, Notes, Label, Selection);
        var cards = await desk.PeekCardsAsync(Label);
        foreach (var card in cards)
        {
            desk.Take(card);
        }

        // Every row points to one entry and the rule is counted once.
        Assert.Equal(selected, cards.Select(card => Assert.Single(card.Sources).Ref));
        Assert.Equal(4, desk.Taken.Count);
        Assert.Contains(rule.Ref, desk.Taken);
        Assert.All(selected, reference => Assert.Contains(reference, desk.Taken));
    }

    /// <summary>R7. `IProjection.Show` requires explicit references from the current selection for series rows and rejects an unobserved reference.</summary>
    [FactAttribute]
    [Requirement<IProjection<string>>(nameof(IProjection<string>.Show))]
    public async Task Series_rows_require_references_read_for_this_display()
    {
        // Only the first note was selected.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var first = Version(Notes, "first");
        var second = Version(Notes, "second");
        turn.Import(first);
        turn.Import(second);
        turn.Import(Version(Pattern, "note"));
        turn.Project(Clerk, Label, Pattern, async (rule, view) =>
        {
            await view.ReadManyAsync(Notes, [first.Ref]);
            Assert.Throws<FocusException>(() => view.Show(rule));
            view.Show(rule, second.Ref);
        });

        // Attempt to cite the other note.
        var desk = turn.Desk(Clerk, Notes, Pattern, Label);

        // No row can be taken.
        await Assert.ThrowsAsync<FocusException>(() => desk.GetCardAsync(Label));
        Assert.Empty(desk.Taken);
    }

    /// <summary>R8. `Scope.Project` replaces the direct display for the named specialist even when the rule has no value. Other specialists keep their own display.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Project))]
    public async Task A_missing_rule_cannot_reveal_the_underlying_display()
    {
        // The shelf has a raw label but the printed pattern is missing.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Import(Version(Label, "draft"));
        turn.Project(Clerk, Label, Pattern, Print);

        // Two departments view the shelf.
        var clerk = turn.Desk(Clerk, Label, Pattern, Stock);
        var warehouse = turn.Desk("warehouse", Label);

        // The draft remains visible only in the warehouse.
        Assert.Empty(await clerk.PeekCardsAsync());
        Assert.Equal("draft", (await warehouse.GetCardAsync(Label))?.Value);
    }

    /// <summary>R9. `Desk.PeekCardsAsync` rebuilds only projections whose inputs or rule changed.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PeekCardsAsync))]
    public async Task Stock_changes_leave_the_journal_display_intact()
    {
        // The journal and stock share a pattern.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Import(Version(Pattern, "today "));
        var reads = 0;
        turn.Project(Clerk, Label, Pattern, Print);
        turn.Project(Clerk, Caption, Pattern, async (rule, view) =>
        {
            reads++;
            view.Show(rule + (await view.ReadAsync(Notes))?.Value);
        });

        // Refresh after a shipment and after a pattern change.
        var desk = turn.Desk(Clerk, Caption, Label, Notes, Stock, Pattern);
        await desk.PeekCardsAsync();
        await desk.PutAsync(Stock, "7");
        var refreshed = await desk.PeekCardsAsync();

        // Only the pattern change requires a second journal read.
        Assert.Equal("today 7", Assert.IsType<Card<string>>(Assert.Single(refreshed, c => c.Name == Label.Name)).Value);
        Assert.Equal(1, reads);
        await desk.PutAsync(Pattern, "now ");
        await desk.PeekCardsAsync();
        Assert.Equal(2, reads);
    }

    /// <summary>R10. `Desk.GetCardAsync` rejects inaccessible inputs before loading them and never substitutes a version from another client.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetCardAsync))]
    public async Task A_projection_cannot_read_a_hidden_input_or_another_clients_note()
    {
        // Two clients each have a journal.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("north"));
        var other = company.Open(new Client("south"));
        var note = Version(Notes, "south entry");
        other.Import(note);
        client.Import(Version(Notes, "north entry"));
        client.Import(Version(Pattern, "entry"));
        client.Import(Stock, _ => throw new InvalidOperationException());
        client.Project(Clerk, Label, Pattern, Print);
        client.Project(Clerk, Caption, Pattern, async (rule, view) =>
        {
            foreach (var item in await view.ReadManyAsync(Notes, [note.Ref]))
            {
                view.Show(rule, item.Ref);
            }
        });

        // This clerk can read the local journal but cannot read stock.
        var desk = client.Desk(Clerk, Label, Caption, Pattern, Notes);

        // The hidden loader never runs and the foreign note is rejected.
        await Assert.ThrowsAsync<FocusException>(() => desk.GetCardAsync(Label));
        await Assert.ThrowsAsync<FocusException>(() => desk.GetCardAsync(Caption));
        Assert.Empty(desk.Taken);
    }

    /// <summary>R11. `Scope.Project` distinguishes names with the same value type and rejects a conflicting type for an existing card name.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Project))]
    public async Task A_card_name_has_one_type_and_separate_names_can_share_a_type()
    {
        // Register two text displays.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Import(Version(Pattern, "shelf"));
        turn.Project(Clerk, Label, Pattern, Print);
        turn.Project(Clerk, Caption, Pattern, Print);

        // A quantity cannot replace the text label.
        var wrong = new FactKey<int>(Label.Name);
        Assert.Throws<FocusException>(() => turn.Project(Clerk, wrong, Pattern, (_, _) => Task.CompletedTask));
        var desk = turn.Desk(Clerk, Label, Caption, Stock, Pattern);

        // Both text displays remain available.
        Assert.Equal(Label.Name, (await desk.GetCardAsync(Label))?.Name);
        Assert.Equal(Caption.Name, (await desk.GetCardAsync(Caption))?.Name);
        await Assert.ThrowsAsync<FocusException>(() => desk.PeekCardsAsync(wrong));
    }

    /// <summary>R12. `Desk.GetCardAsync` records the rule and all observed single inputs when a projection emits no rows. Peeking at that display records nothing.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetCardAsync))]
    public async Task An_empty_display_records_the_inputs_behind_its_absence()
    {
        // A missing stock count suppresses the label.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var rule = Version(Pattern, "available");
        turn.Import(rule);
        turn.Project(Clerk, Label, Pattern, async (prefix, view) =>
        {
            if (await view.ReadAsync(Stock) is not null)
            {
                view.Show(prefix);
            }
        });

        // Preview, then explicitly request the missing label.
        var desk = turn.Desk(Clerk, Label, Pattern, Stock);
        Assert.Empty(await desk.PeekCardsAsync(Label));
        Assert.Empty(desk.Taken);
        Assert.Null(await desk.GetCardAsync(Label));

        // Both observations explain why no label appeared.
        Assert.Equal(new[] { rule.Ref, new FactRef(Guid.Empty, Stock.Name) }, desk.Taken);
    }

    /// <summary>R13. `Scope.Project` lets a nearer floor replace an inherited display of the same type. A duplicate on one floor fails, and different specialists can use different display types.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Project))]
    public async Task The_nearest_display_wins_for_each_specialist()
    {
        // Both departments use the same label name.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("south"));
        var count = new FactKey<int>(Label.Name);
        company.Import(Version(Pattern, "company"));
        company.Project(Clerk, Label, Pattern, Print);
        company.Project("warehouse", count, Pattern, (_, view) =>
        {
            view.Show(9);
            return Task.CompletedTask;
        });

        // This client has a custom label.
        client.Project(Clerk, Label, Pattern, (_, view) =>
        {
            view.Show("local");
            return Task.CompletedTask;
        });
        Assert.Throws<FocusException>(() => client.Project(Clerk, Label, Pattern, Print));

        // The warehouse still sees the company quantity.
        Assert.Equal("local", (await client.Desk(Clerk, Label, Pattern).GetCardAsync(Label))?.Value);
        Assert.Equal(9, (await client.Desk("warehouse", count, Pattern).GetCardAsync(count))?.Value);
    }

    /// <summary>R14. `IProjection.Show` accepts a single source read alongside another in parallel and an empty selection. A later call cannot alter a completed display.</summary>
    [FactAttribute]
    [Requirement<IProjection<string>>(nameof(IProjection<string>.Show))]
    public async Task Parallel_reads_and_an_empty_selection_leave_a_stable_display()
    {
        // Open two inputs concurrently while the journal is empty.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Import(Version(Pattern, "shelf"));
        turn.Import(Stock, _ => Task.FromResult<Fact<string>?>(Version(Stock, "8")));
        turn.Import(Discount, _ => Task.FromResult<Fact<string>?>(Version(Discount, "none")));
        IProjection<string>? retained = null;
        turn.Project(Clerk, Label, Pattern, async (rule, view) =>
        {
            retained = view;
            var inputs = await Task.WhenAll(view.ReadAsync(Stock), view.ReadAsync(Discount));
            await view.ReadManyAsync(Notes, []);
            view.Show(rule, inputs[0]!.Ref);
        });

        // Attempt to append to the completed display.
        var desk = turn.Desk(Clerk, Label, Pattern, Stock, Discount, Notes);
        var card = await desk.GetCardAsync(Label);
        Assert.Throws<FocusException>(() => retained!.Show("late"));

        // The same single card still has both original sources.
        Assert.Equal(2, card!.Sources.Count);
        Assert.Same(card, Assert.Single(await desk.PeekCardsAsync(Label)));
    }

    /// <summary>R15. `Desk.PeekCardsAsync` hides a pending local source even when an ancestor has a value and the builder catches the interrupted read.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PeekCardsAsync))]
    public async Task A_pending_local_count_suppresses_the_company_fallback()
    {
        // Local stock can differ from the default.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("north"));
        company.Import(Version(Pattern, "stock"));
        company.Import(Version(Stock, "company"));
        client.Import(Stock, _ => Task.FromResult<Fact<string>?>(Version(Stock, "local")));
        client.Project(Clerk, Label, Pattern, async (_, view) =>
        {
            try
            {
                view.Show((await view.ReadAsync(Stock))!.Value!);
            }
            catch (Exception)
            {
                throw new InvalidOperationException("The display cannot render yet.");
            }
        });

        // Browse the label before explicitly opening it.
        var desk = client.Desk(Clerk, Stock, Pattern, Label);
        Assert.Empty(await desk.PeekCardsAsync(Label));

        // Only the local count can appear.
        Assert.Equal("local", (await desk.GetCardAsync(Label))?.Value);
    }

    /// <summary>R16. `Desk.OpenCardsAsync` loads the requested display without taking it. `IProjection.ReadAllAsync` includes newly appended entries and each row cites only its own entry.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.OpenCardsAsync))]
    public async Task Opening_a_journal_shows_each_new_entry_without_taking_it()
    {
        // Load the first journal entry on demand.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var first = Version(Notes, "first");
        turn.Import(Notes, _ => Task.FromResult<Fact<string>?>(first));
        turn.Import(Version(Pattern, "note "));
        turn.Project(Clerk, Label, Pattern, async (rule, view) =>
        {
            foreach (var note in await view.ReadAllAsync(Notes))
            {
                view.Show(rule + note.Value, note.Ref);
            }
        });

        // Open the journal and append another entry.
        var desk = turn.Desk(Clerk, Label, Notes, Pattern);
        Assert.Single(await desk.OpenCardsAsync(Label));
        var second = await turn.Desk("warehouse").PutAsync(Notes, "second");
        var cards = await desk.OpenCardsAsync(Label);

        // The clerk can still choose which row to take.
        Assert.Equal(new[] { first.Ref, second.Ref }, cards.Select(c => Assert.Single(c.Sources).Ref));
        Assert.Empty(desk.Taken);
    }

    /// <summary>R17. `IProjection.ReadAllAsync` on an empty journal records its named empty slot when the desk takes a placeholder or explicitly requests a missing card.</summary>
    [FactAttribute]
    [Requirement<IProjection<string>>(nameof(IProjection<string>.ReadAllAsync))]
    public async Task An_empty_journal_is_evidence_for_a_placeholder_or_a_missing_card()
    {
        // The buyer has no notes.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var pattern = Version(Pattern, "No notes");
        turn.Import(pattern);
        turn.Project(Clerk, Label, Pattern, async (text, view) =>
        {
            if ((await view.ReadAllAsync(Notes)).Count == 0)
            {
                view.Show(text);
            }
        });
        turn.Project(Clerk, Caption, Pattern, async (_, view) => { await view.ReadAllAsync(Notes); });

        // One display prints a placeholder, the other stays empty.
        var first = turn.Desk(Clerk, Label, Pattern, Notes);
        var second = turn.Desk(Clerk, Caption, Pattern, Notes);
        var placeholder = await first.GetCardAsync(Label);
        Assert.Null(await second.GetCardAsync(Caption));

        // Both observations retain the empty slot without inventing a source.
        Assert.Empty(Assert.IsType<Card<string>>(placeholder).Sources);
        var expected = new[] { pattern.Ref, new FactRef(Guid.Empty, Notes.Name) };
        Assert.Equal(expected, first.Taken);
        Assert.Equal(expected, second.Taken);
    }

    /// <summary>R18. `Desk.GetCardAsync` reports a missing direct input once. A preview of the same empty display is silent.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetCardAsync))]
    public async Task Requesting_a_missing_stock_card_reports_the_empty_slot()
    {
        // The warehouse has no count yet.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var desk = turn.Desk(Clerk, Stock);
        var missing = new List<string>();
        turn.Missing += (_, key) => missing.Add(key.Name);

        // Preview first, then ask for stock.
        Assert.Empty(await desk.PeekCardsAsync(Stock));
        Assert.Empty(missing);
        Assert.Null(await desk.GetCardAsync(Stock));

        // Only the request records an absence.
        Assert.Equal(Stock.Name, Assert.Single(missing));
        Assert.Equal(new FactRef(Guid.Empty, Stock.Name), Assert.Single(desk.Taken));
    }
}
