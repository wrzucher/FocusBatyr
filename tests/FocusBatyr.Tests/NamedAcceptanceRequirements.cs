using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class NamedAcceptanceRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>N7. AcceptAsync activates only the named entry identified by the supplied EntryId on the receiving floor. It reuses the original entry with its ID, author, creation floor and history. Until acceptance, the child write leaves the receiving floor unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task Acceptance_activates_only_the_selected_original_child_entry()
    {
        // The display has a draft, a caption and a general label ready for review.
        var clock = new MuseumClock(DateTimeOffset.UnixEpoch);
        using var services = MuseumFixture.BuildServices(clock: clock);
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var draft = new Fact<Label>("Draft");
        var caption = new Fact<string>("Caption");
        var exhibitId = await exhibit.SetAsync(draft, new Label("Exhibit draft"), "curator", Ct);
        var displayDraft = new Label("Glazed stoneware bowl");
        var displayId = await display.SetAsync(draft, displayDraft, "editor", Ct);
        await display.SetAsync(caption, "Stoneware", "installer", Ct);
        await display.SetAsync(new Label("Gallery label"), "curator", Ct);
        var original = await store.GetEntryAsync(draft, displayId, Ct);

        // The curator selects the display draft an hour after the editor posted it.
        Assert.Equal(exhibitId, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        clock.Now += TimeSpan.FromHours(1);
        await exhibit.AcceptAsync(draft, displayId, Ct);

        // The exhibit serves the original draft with its credit and archive date.
        var accepted = await exhibit.ReadEntryAsync(draft, Ct);
        Assert.NotNull(accepted);
        Assert.Equal(displayId, accepted.Id);
        Assert.Same(displayDraft, accepted.Value);
        Assert.Equal("editor", accepted.Author);
        Assert.Equal(original.CreatedAt, accepted.CreatedAt);
        Assert.Same(displayDraft, (await store.GetEntryAsync(draft, displayId, Ct)).Value);
        Assert.Equal("Exhibit draft", (await store.GetEntryAsync(draft, exhibitId, Ct)).Value.Text);
        Assert.Null(await exhibit.ReadAsync(caption, Ct));
        Assert.Null(await exhibit.ReadAsync<Label>(Ct));
    }

    /// <summary>N8. AcceptAsync can select a child version that has already been replaced. Later child writes leave the accepted version active on the receiving floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task The_curator_can_accept_an_earlier_draft_and_keep_it_through_later_edits()
    {
        // The display editor has already revised the original draft.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var draft = new Fact<string>("Draft");
        var original = await display.SetAsync(draft, "Stoneware bowl", "editor", Ct);
        var revised = await display.SetAsync(draft, "Glazed bowl", "editor", Ct);

        // The curator selects the original and the display editor makes another revision.
        await exhibit.AcceptAsync(draft, original, Ct);
        Assert.Equal(original, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(revised, (await display.ReadEntryAsync(draft, Ct))?.Id);
        var latest = await display.SetAsync(draft, "Glazed stoneware bowl", "editor", Ct);

        // The exhibit keeps the chosen draft while the display serves its latest draft.
        Assert.Equal(original, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(latest, (await display.ReadEntryAsync(draft, Ct))?.Id);
    }

    /// <summary>N9. Sequential AcceptAsync calls for the same name make the last accepted entry active, even when acceptance reverses creation order.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task The_last_acceptance_wins_when_drafts_are_selected_in_reverse_creation_order()
    {
        // Two displays have submitted drafts in morning-to-afternoon order.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var morning = exhibit.Then<Turn>("morning");
        var afternoon = exhibit.Then<Turn>("afternoon");
        var draft = new Fact<string>("Draft");
        var early = await morning.SetAsync(draft, "Stoneware bowl", "cataloger", Ct);
        var late = await afternoon.SetAsync(draft, "Glazed bowl", "editor", Ct);

        // The curator selects the afternoon draft first and the morning draft second.
        await exhibit.AcceptAsync(draft, late, Ct);
        Assert.Equal(late, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        await exhibit.AcceptAsync(draft, early, Ct);

        // The exhibit serves the last selection and the first is still in the archive.
        Assert.Equal(early, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal("Glazed bowl", (await store.GetEntryAsync(draft, late, Ct)).Value);
    }

    /// <summary>N10. After AcceptAsync, named reads still select the nearest active entry. A child keeps its own override, a sibling can inherit the accepted version, and each unaccepted child value stays visible only in its own chain.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task Displays_inherit_the_accepted_draft_when_they_have_no_local_override()
    {
        // Two displays have local drafts and the guided display has none.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("moonstone");
        var exhibit = museum.Then<Exhibit>("ceramics");
        var morning = exhibit.Then<Turn>("morning");
        var afternoon = exhibit.Then<Turn>("afternoon");
        var guided = exhibit.Then<Turn>("guided");
        var draft = new Fact<string>("Draft");
        var chosen = await morning.SetAsync(draft, "Stoneware bowl", "cataloger", Ct);
        var morningEdit = await morning.SetAsync(draft, "Wheel-thrown bowl", "editor", Ct);
        var afternoonEdit = await afternoon.SetAsync(draft, "Glazed bowl", "editor", Ct);

        // The exhibit curator selects the original morning draft.
        await exhibit.AcceptAsync(draft, chosen, Ct);

        // Each display serves its closest draft, and acceptance stops at the exhibit.
        Assert.Equal(chosen, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(chosen, (await guided.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(morningEdit, (await morning.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(afternoonEdit, (await afternoon.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Null(await museum.ReadEntryAsync(draft, Ct));
    }

    /// <summary>N11. A write on the receiving floor after AcceptAsync leaves the child's active entry and historical versions unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task An_exhibit_write_keeps_the_displays_active_draft_and_history()
    {
        // The curator has accepted the display editor's current draft.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var draft = new Fact<string>("Draft");
        var first = await display.SetAsync(draft, "Stoneware bowl", "cataloger", Ct);
        var chosen = await display.SetAsync(draft, "Glazed bowl", "editor", Ct);
        await exhibit.AcceptAsync(draft, chosen, Ct);

        // The curator publishes a separate exhibit draft.
        var published = await exhibit.SetAsync(draft, "Glazed stoneware bowl", "curator", Ct);

        // The display keeps its current draft and both versions stay in the archive.
        Assert.Equal(published, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(chosen, (await display.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal("Stoneware bowl", (await store.GetEntryAsync(draft, first, Ct)).Value);
        Assert.Equal("Glazed bowl", (await store.GetEntryAsync(draft, chosen, Ct)).Value);
    }

    /// <summary>N12. AcceptAsync throws InvalidCastException for a different name, a different value type or a type-only entry, and KeyNotFoundException for an unknown ID or an entry from another store. Failed acceptance leaves the receiving floor unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task Acceptance_checks_entry_identity_and_store_before_changing_the_exhibit()
    {
        // Two independent catalogs have the same exhibit and display keys.
        using var services = MuseumFixture.BuildServices();
        using var independent = MuseumFixture.BuildServices();
        var exhibit = services.GetRequiredService<ScopeStore>().Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var other = independent.GetRequiredService<ScopeStore>().Open<Museum>("moonstone")
            .Then<Exhibit>("ceramics").Then<Turn>("morning");
        var draft = new Fact<Label>("Draft");
        var exhibitId = await exhibit.SetAsync(draft, new Label("Exhibit draft"), "curator", Ct);
        var displayId = await display.SetAsync(draft, new Label("Display draft"), "editor", Ct);
        var labelId = await display.SetAsync(new Label("Gallery label"), "installer", Ct);
        var foreignId = await other.SetAsync(draft, new Label("Independent draft"), "cataloger", Ct);

        // The curator tries mismatched and unavailable catalog entries.
        await Assert.ThrowsAsync<InvalidCastException>(() => exhibit.AcceptAsync(new Fact<Label>("draft"), displayId, Ct));
        await Assert.ThrowsAsync<InvalidCastException>(() => exhibit.AcceptAsync(new Fact<string>("Draft"), displayId, Ct));
        await Assert.ThrowsAsync<InvalidCastException>(() => exhibit.AcceptAsync(draft, labelId, Ct));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => exhibit.AcceptAsync(draft, default, Ct));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => exhibit.AcceptAsync(draft, foreignId, Ct));

        // The exhibit still serves its own draft and gained no additional draft or label.
        Assert.Equal(exhibitId, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Null(await exhibit.ReadEntryAsync(new Fact<string>("draft"), Ct));
        Assert.Null(await exhibit.ReadEntryAsync<Label>(Ct));
    }

    /// <summary>N13. AcceptAsync throws InvalidOperationException when the entry was created on the receiving floor, under a different parent or on a deeper descendant, even if the direct child has accepted it. Failed acceptance leaves the receiving floor unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task Only_the_parent_of_the_creation_floor_can_accept_a_draft()
    {
        // The museum, a display and a separate museum's exhibit each have their own draft.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("moonstone");
        var exhibit = museum.Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var other = store.Open<Museum>("sunstone").Then<Exhibit>("ceramics");
        var draft = new Fact<string>("Draft");
        var museumId = await museum.SetAsync(draft, "Museum draft", "curator", Ct);
        var displayId = await display.SetAsync(draft, "Display draft", "editor", Ct);
        var otherId = await other.SetAsync(draft, "Other exhibit draft", "editor", Ct);

        // The museum tries drafts from outside its direct exhibits.
        await Assert.ThrowsAsync<InvalidOperationException>(() => museum.AcceptAsync(draft, museumId, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => museum.AcceptAsync(draft, otherId, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => museum.AcceptAsync(draft, displayId, Ct));
        await exhibit.AcceptAsync(draft, displayId, Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(() => museum.AcceptAsync(draft, displayId, Ct));

        // The exhibit can accept that display draft again while the museum keeps its own.
        await exhibit.AcceptAsync(draft, displayId, Ct);
        Assert.Equal(museumId, (await museum.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(displayId, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
    }

    /// <summary>N14. AcceptAsync throws InvalidOperationException for a default fact handle and OperationCanceledException for a canceled token, leaving the receiving floor unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AcceptAsync))]
    public async Task A_missing_fact_handle_or_canceled_selection_leaves_the_exhibit_unchanged()
    {
        // The display has submitted a revision of the exhibit draft.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var draft = new Fact<string>("Draft");
        var exhibitId = await exhibit.SetAsync(draft, "Exhibit draft", "curator", Ct);
        var displayId = await display.SetAsync(draft, "Display draft", "editor", Ct);
        var canceled = new CancellationToken(canceled: true);

        // The curator tries a missing draft handle and then cancels a valid selection.
        await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.AcceptAsync<string>(default, displayId, Ct));
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() => exhibit.AcceptAsync(draft, displayId, canceled));

        // The exhibit still serves the curator's draft.
        Assert.Equal(canceled, exception.CancellationToken);
        Assert.Equal(exhibitId, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
    }
}
