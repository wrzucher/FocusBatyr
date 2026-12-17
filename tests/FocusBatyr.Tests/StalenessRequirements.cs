using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class StalenessRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A1. A fact without staleness rules stays fresh until replaced, marked stale, or retracted.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadEntryAsync))]
    public async Task An_entry_without_a_staleness_rule_stays_fresh_as_time_passes()
    {
        // The museum writes a permanent collection label.
        var clock = new MuseumClock(DateTimeOffset.UnixEpoch);
        await using var services = ProviderMuseum.Build(clock: clock);
        var museum = ProviderMuseum.Open(services).At<Museum>();
        var original = await museum.SetAsync(new Label("Ceramics"), "registrar", Ct);

        // The label is read years later, then replaced.
        clock.Now += TimeSpan.FromDays(1000);
        var beforeReplacement = await museum.ResolveRequiredEntryAsync<Label>(Ct);
        var replacement = await museum.SetAsync(new Label("Glazed vessels"), "registrar", Ct);

        // Time did not expire the original label, and the replacement is fresh.
        Assert.Equal(original, beforeReplacement.Id);
        Assert.False(beforeReplacement.IsStale);
        var current = await museum.ResolveRequiredEntryAsync<Label>(Ct);
        Assert.Equal(replacement, current.Id);
        Assert.False(current.IsStale);
    }

    /// <summary>A2. A fact with `[StaleAfter]` (or `staleAfter` on `SetAsync`) becomes stale after that period measured by `TimeProvider`. `ReadAsync&lt;T&gt;()` and `ReadEntryAsync&lt;T&gt;()` still return the expired entry, marked stale; `ResolveAsync&lt;T&gt;()` recomputes it on the kind's home floor when the kind has a provider, and otherwise treats the expired entry as absent: it reads further up the chain or from the home floor's provider, and returns `null` when neither yields a value.</summary>
    [Fact]
    [Requirement<Entry<TimedCount>>(nameof(Entry<TimedCount>.IsStale))]
    public async Task Expiration_is_visible_to_passive_reads_and_computing_reads_refresh_or_fall_back()
    {
        // The exhibit has a timed count, a local caption and a backup caption at the museum.
        var clock = new MuseumClock(DateTimeOffset.UnixEpoch);
        await using var services = ProviderMuseum.Build(clock: clock);
        var exhibit = ProviderMuseum.Open(services);
        var museum = exhibit.At<Museum>();
        var visit = exhibit.Then<Turn>("morning");
        var count = await visit.ResolveRequiredEntryAsync<TimedCount>(Ct);
        var backup = await museum.SetAsync(new TimedCaption("Museum caption"), "desk", TimeSpan.FromHours(1), Ct);
        var local = await exhibit.SetAsync(new TimedCaption("Exhibit caption"), "installer", Ct);
        await visit.SetAsync(new Label("Today's label"), "desk", staleAfter: TimeSpan.FromSeconds(10), ct: Ct);
        var temporaryOverride = await visit.SetAsync(new TimedCount(50), "visit desk", TimeSpan.FromSeconds(5), Ct);

        // The count and local captions pass their deadlines.
        clock.Now += TimeSpan.FromSeconds(10);
        Assert.Equal(local, (await visit.ReadEntryAsync<TimedCaption>(Ct))?.Id);
        Assert.True((await visit.ReadEntryAsync<TimedCaption>(Ct))?.IsStale);
        Assert.Equal(new TimedCaption("Exhibit caption"), await visit.ReadAsync<TimedCaption>(Ct));
        Assert.True((await exhibit.ReadEntryAsync<TimedCount>(Ct))?.IsStale);
        Assert.Equal(temporaryOverride, (await visit.ReadEntryAsync<TimedCount>(Ct))?.Id);
        Assert.True((await visit.ReadEntryAsync<Label>(Ct))?.IsStale);
        var refreshed = await visit.ResolveRequiredEntryAsync<TimedCount>(Ct);

        // Computing reads use the fresh home count or fall back to the caption at the museum.
        Assert.NotEqual(count.Id, refreshed.Id);
        Assert.Equal(refreshed.Id, (await exhibit.ReadEntryAsync<TimedCount>(Ct))?.Id);
        Assert.False(refreshed.IsStale);
        Assert.Equal(2, refreshed.Value.Number);
        Assert.Equal(backup, (await visit.ResolveRequiredEntryAsync<TimedCaption>(Ct)).Id);
        Assert.Null(await visit.ResolveAsync<Label>(Ct));
    }

    /// <summary>A3. `scope.StaleAsync&lt;T&gt;(author)` and `scope.StaleAsync&lt;T&gt;(author, because)` mark the active entry on `scope`'s floor stale with author and optional cause `EntryId` (`ReadAsync&lt;T&gt;()` still returns its value, while the next `ResolveAsync&lt;T&gt;()` handles it as A2 handles an expired entry, on any floor); when `scope`'s floor has no active entry, `StaleAsync` is a no-op on `T`'s home floor and throws an error on any other floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.StaleAsync))]
    public async Task Staling_targets_the_current_floor_and_refreshes_only_at_home()
    {
        // The visit uses its own ticket, count and caption, and the exhibit has a local label.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        var museum = exhibit.At<Museum>();
        var museumLabel = new Label("Collection");
        var exhibitLabel = new Label("Glazed vessels");
        var visitCount = new TimedCount(50);
        var visitCaption = new TimedCaption("Morning visit");
        await museum.SetAsync(museumLabel, "registrar", Ct);
        await exhibit.SetAsync(exhibitLabel, "installer", Ct);
        await visit.SetAsync(visitCount, "visit desk", Ct);
        await visit.SetAsync(visitCaption, "visit desk", Ct);
        await exhibit.StaleAsync<ExhibitTicket>("desk", Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await visit.StaleAsync<ExhibitTicket>("desk", Ct));
        var first = await exhibit.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        var local = new ExhibitTicket(Guid.NewGuid());
        var localId = await visit.SetAsync(local, "visit desk", Ct);

        // The visit marks its own override stale, then the exhibit marks the home ticket stale.
        await visit.StaleAsync<ExhibitTicket>("visit desk", first.Id, Ct);
        Assert.Equal(local, await visit.ReadAsync<ExhibitTicket>(Ct));
        Assert.True((await visit.ReadEntryAsync<ExhibitTicket>(Ct))?.IsStale);
        Assert.Equal(first.Id, (await visit.ResolveRequiredEntryAsync<ExhibitTicket>(Ct)).Id);
        Assert.Equal(1, log.ExhibitTickets);
        await exhibit.StaleAsync<ExhibitTicket>("desk", localId, Ct);
        Assert.True((await exhibit.ReadEntryAsync<ExhibitTicket>(Ct))?.IsStale);
        var next = await visit.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);

        // The override remains available to passive readers and the home provider issued a new ticket.
        Assert.Equal(localId, (await visit.ReadEntryAsync<ExhibitTicket>(Ct))?.Id);
        Assert.NotEqual(first.Id, next.Id);
        Assert.Equal(next.Id, (await exhibit.ReadEntryAsync<ExhibitTicket>(Ct))?.Id);
        Assert.Equal(2, log.ExhibitTickets);

        // The desks mark the local label, count and caption stale.
        await exhibit.StaleAsync<Label>("installer", Ct);
        await visit.StaleAsync<TimedCount>("visit desk", Ct);
        await visit.StaleAsync<TimedCaption>("visit desk", Ct);

        // The visit still sees its local values on passive reads.
        Assert.Equal(exhibitLabel, await visit.ReadAsync<Label>(Ct));
        Assert.Equal(visitCount, await visit.ReadAsync<TimedCount>(Ct));
        Assert.Equal(visitCaption, await visit.ReadAsync<TimedCaption>(Ct));

        // The museum has a backup label, the exhibit can count, and no one has a backup caption.
        Assert.Equal(museumLabel, await visit.ResolveAsync<Label>(Ct));
        Assert.Equal(new TimedCount(1), await visit.ResolveAsync<TimedCount>(Ct));
        Assert.Equal(1, log.TimedCounts);
        Assert.Equal(new TimedCount(1), await exhibit.ReadAsync<TimedCount>(Ct));
        Assert.Null(await visit.ResolveAsync<TimedCaption>(Ct));
    }

    /// <summary>A4. When a kind is configured with `StaleBehavior.Cascade`, its entry is stale as soon as any input it was computed from is no longer the entry the chain serves (a newer version on any floor of the chain, an override on a lower floor, or a retraction). Before serving such a kind, `ResolveAsync&lt;T&gt;()` first refreshes its stale inputs (marked by `StaleAsync` or expired by `StaleAfter`) through `ResolveAsync`: an input whose refreshed entry keeps the same `EntryId` leaves the derived entry fresh, while an input recomputed into a new entry or withdrawn makes `ResolveAsync&lt;T&gt;()` recompute the derived entry. When configured with `StaleBehavior.NoAction` (the default), changes of its inputs leave the derived entry fresh.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveRequiredEntryAsync))]
    public async Task Cascade_uses_the_home_chain_and_refreshes_inputs()
    {
        // The museum owns the caption, the exhibit derives captions and one visit has a reader.
        var clock = new MuseumClock(DateTimeOffset.UnixEpoch);
        await using var services = ProviderMuseum.Build(clock: clock);
        var exhibit = ProviderMuseum.Open(services);
        var museum = exhibit.At<Museum>();
        var visit = exhibit.Then<Turn>("morning");
        var deskCaption = await museum.SetAsync(new TimedCaption("Museum"), "desk", TimeSpan.FromHours(1), Ct);
        var live = await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct);
        var cached = await visit.ResolveRequiredEntryAsync<CachedCaption>(Ct);
        var visitorCaption = await visit.ResolveRequiredEntryAsync<VisitorCaption>(Ct);

        // A new museum caption replaces the original, followed by an exhibit override.
        await museum.SetAsync(new TimedCaption("Collection"), "desk", TimeSpan.FromHours(1), Ct);
        await exhibit.ConfirmAsync<LiveCaption>("registrar", Ct);
        Assert.True((await visit.ReadEntryAsync<LiveCaption>(Ct))?.IsStale);
        var updatedVisitor = await visit.ResolveRequiredEntryAsync<VisitorCaption>(Ct);
        var changed = await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct);
        Assert.NotEqual(live.Id, changed.Id);
        Assert.NotEqual(visitorCaption.Id, updatedVisitor.Id);
        Assert.Equal("Collection", updatedVisitor.Value.Value);
        var overrideId = await exhibit.SetAsync(new TimedCaption("Exhibit"), "desk", Ct);
        var overridden = await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct);
        Assert.Equal(overrideId, Assert.Single(overridden.InputIds));
        Assert.Equal("Exhibit", overridden.Value.Value);

        // A visit caption leaves the shared exhibit caption fresh for both visits.
        await visit.SetAsync(new TimedCaption("Morning visit"), "visit desk", Ct);
        var otherVisit = exhibit.Then<Turn>("afternoon");
        Assert.False((await visit.ReadEntryAsync<LiveCaption>(Ct))?.IsStale);
        Assert.False((await otherVisit.ReadEntryAsync<LiveCaption>(Ct))?.IsStale);
        Assert.Equal(overridden.Id, (await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct)).Id);
        Assert.Equal(overridden.Id, (await otherVisit.ResolveRequiredEntryAsync<LiveCaption>(Ct)).Id);

        // A confirmed input retains its ID, then expiration and retraction restore the museum caption.
        await exhibit.StaleAsync<TimedCaption>("desk", Ct);
        await exhibit.ConfirmAsync<TimedCaption>("registrar", Ct);
        Assert.Equal(overridden.Id, (await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct)).Id);
        clock.Now += TimeSpan.FromSeconds(10);
        var expired = await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct);
        Assert.Equal("Collection", expired.Value.Value);
        Assert.NotEqual(overridden.Id, expired.Id);
        var local = await exhibit.SetAsync(new TimedCaption("Exhibit"), "registrar", Ct);
        Assert.Equal(local, Assert.Single((await visit.ResolveRequiredEntryAsync<LiveCaption>(Ct)).InputIds));
        await exhibit.RetractAsync<TimedCaption>("registrar", Ct);
        Assert.Equal("Collection", (await visit.ResolveRequiredAsync<LiveCaption>(Ct)).Value);
        Assert.Equal(cached.Id, (await visit.ResolveRequiredEntryAsync<CachedCaption>(Ct)).Id);
        Assert.Equal(deskCaption, Assert.Single(cached.InputIds));

        // The count can refresh itself, and the board follows its new version after both forms of staleness.
        var board = await visit.ResolveRequiredEntryAsync<CountCaption>(Ct);
        var count = Assert.Single(board.InputIds);
        await exhibit.StaleAsync<TimedCount>("desk", Ct);
        var refreshed = await visit.ResolveRequiredEntryAsync<CountCaption>(Ct);
        Assert.NotEqual(count, Assert.Single(refreshed.InputIds));
        Assert.Equal(2, refreshed.Value.Number);
        clock.Now += TimeSpan.FromSeconds(10);
        var afterExpiration = await visit.ResolveRequiredEntryAsync<CountCaption>(Ct);
        Assert.NotEqual(refreshed.Id, afterExpiration.Id);
        Assert.Equal(3, afterExpiration.Value.Number);
    }

    /// <summary>A5. `scope.ConfirmAsync&lt;T&gt;(author)` appends a confirmation with author and timestamp to the active entry on `scope`'s floor (restoring freshness if stale and resetting `StaleAfter` without running the provider); confirming when `scope`'s floor has no active entry throws an error.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ConfirmAsync))]
    public async Task A_confirmation_restores_freshness_and_restarts_expiration_without_recomputing()
    {
        // The desk has a timed count at the exhibit and no count on the visit's floor.
        var clock = new MuseumClock(DateTimeOffset.UnixEpoch);
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log, clock);
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        var original = await exhibit.ResolveRequiredEntryAsync<TimedCount>(Ct);
        await exhibit.StaleAsync<TimedCount>("desk", Ct);
        clock.Now += TimeSpan.FromSeconds(20);

        // The registrar confirms the exhibit's count and tries confirming on the visit's empty floor.
        await exhibit.ConfirmAsync<TimedCount>("registrar", Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await visit.ConfirmAsync<TimedCount>("desk", Ct));
        clock.Now += TimeSpan.FromSeconds(9);
        var confirmed = await visit.ResolveRequiredEntryAsync<TimedCount>(Ct);

        // The same count is served through the confirmation window and expires at the new deadline.
        Assert.Equal(original.Id, confirmed.Id);
        Assert.Equal(original.CreatedAt, confirmed.CreatedAt);
        Assert.False(confirmed.IsStale);
        Assert.Equal(1, log.TimedCounts);
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.True((await exhibit.ReadEntryAsync<TimedCount>(Ct))?.IsStale);
    }

    /// <summary>A6. `scope.RetractAsync&lt;T&gt;(author)` and `scope.RetractAsync&lt;T&gt;(author, because)` withdraw the active entry on `scope`'s floor (falling back to any entry on a higher floor) while preserving history by `EntryId`; when `scope`'s floor has no active entry, `RetractAsync` is a no-op on `T`'s home floor and throws an error on any other floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.RetractAsync))]
    public async Task A_retraction_withdraws_the_active_version_without_losing_history()
    {
        // The exhibit replaced a local label, and the museum still has its general label.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var museum = exhibit.At<Museum>();
        var store = services.GetRequiredService<ScopeStore>();
        var fallback = await museum.SetAsync(new Label("Collection"), "desk", Ct);
        var old = await exhibit.SetAsync(new Label("Pottery"), "installer", Ct);
        var latest = await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);
        var note = await exhibit.SetAsync(new CatalogNote("On display"), "registrar", Ct);

        // The registrar withdraws the new label and then the museum's backup.
        await exhibit.RetractAsync<Label>("registrar", old, Ct);
        var visible = await exhibit.ResolveRequiredEntryAsync<Label>(Ct);
        await museum.RetractAsync<Label>("desk", Ct);
        await museum.RetractAsync<Label>("desk", Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await exhibit.RetractAsync<Label>("desk", Ct));

        // The catalog log rejects edits to its stored note and to its lifetime.
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await exhibit.RetractAsync<CatalogNote>("desk", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await exhibit.RetractAsync<CatalogNote>("desk", old, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await exhibit.StaleAsync<CatalogNote>("desk", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await exhibit.StaleAsync<CatalogNote>("desk", old, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await exhibit.ConfirmAsync<CatalogNote>("desk", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await exhibit.SetAsync(new CatalogNote("Temporary"), "desk", TimeSpan.FromMinutes(1), Ct));

        // Both label versions remain in history, and the note stays in the log.
        Assert.Equal(note, Assert.Single(await exhibit.GetAllAsync<CatalogNote>(Ct)).Id);
        Assert.Equal(fallback, visible.Id);
        Assert.Null(await exhibit.ReadEntryAsync<Label>(Ct));
        Assert.Equal(new Label("Glazed vessels"), (await store.GetEntryAsync<Label>(latest, Ct)).Value);
        Assert.Equal(new Label("Pottery"), (await store.GetEntryAsync<Label>(old, Ct)).Value);
    }

    /// <summary>A7. When recomputing a stale entry on its home floor produces `null` or lacks a required input, the stale entry is withdrawn on its home floor so neither `ResolveAsync` nor `ReadAsync` serves the invalidated value.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_failed_recomputation_withdraws_the_stale_home_entry()
    {
        // The exhibit has placards for two loans.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var store = services.GetRequiredService<ScopeStore>();
        var first = ProviderMuseum.Open(services);
        var second = first.At<Museum>().Then<Exhibit>("textiles");
        var visit = second.Then<Turn>("morning");
        await first.SetAsync(new LoanCode("CER-42"), "registrar", Ct);
        await second.SetAsync(new LoanCode("TEX-30"), "registrar", Ct);
        var firstPlacard = await first.ResolveRequiredEntryAsync<LoanPlacard>(Ct);
        var secondPlacard = await second.ResolveRequiredEntryAsync<LoanPlacard>(Ct);
        var card = await visit.ResolveRequiredEntryAsync<LoanCard>(Ct);

        // The first provider withdraws its result and the second loses its required code.
        log.HasLoanPlacard = false;
        await first.StaleAsync<LoanPlacard>("desk", Ct);
        await second.RetractAsync<LoanCode>("registrar", Ct);
        await second.StaleAsync<LoanPlacard>("desk", Ct);
        Assert.Null(await first.ResolveAsync<LoanPlacard>(Ct));
        Assert.Null(await second.ResolveAsync<LoanPlacard>(Ct));
        await visit.StaleAsync<LoanCard>("desk", Ct);
        var missing = await Assert.ThrowsAsync<FocusMissingFactException>(() => visit.ResolveRequiredAsync<LoanCard>(Ct));
        Assert.Contains(nameof(LoanCode), missing.Explain);

        // Passive readers lose both invalid placards while their histories remain available.
        Assert.Null(await first.ReadAsync<LoanPlacard>(Ct));
        Assert.Null(await second.ReadAsync<LoanPlacard>(Ct));
        Assert.Null(await visit.ReadAsync<LoanCard>(Ct));
        Assert.Equal(card.Value, (await store.GetEntryAsync<LoanCard>(card.Id, Ct)).Value);
        Assert.Equal(firstPlacard.Value, (await store.GetEntryAsync<LoanPlacard>(firstPlacard.Id, Ct)).Value);
        Assert.Equal(secondPlacard.Value, (await store.GetEntryAsync<LoanPlacard>(secondPlacard.Id, Ct)).Value);
    }

    /// <summary>E1. Every `[Provides]` execution records the exact `EntryId`s of the facts it received or read.</summary>
    [Fact]
    [Requirement<Entry<AuditCard>>(nameof(Entry<AuditCard>.InputIds))]
    public async Task A_computed_entry_records_exact_parameter_and_dynamic_read_entry_ids()
    {
        // The registrar has a label, two catalog notes and a revised collection code.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var museum = exhibit.At<Museum>();
        var visit = exhibit.Then<Turn>("morning");
        var label = await museum.SetAsync(new Label("Glazed vessels"), "installer", Ct);
        var note1 = await museum.SetAsync(new CatalogNote("Opening"), "desk", Ct);
        var note2 = await exhibit.SetAsync(new CatalogNote("Checked"), "registrar", Ct);
        await exhibit.SetAsync(new CollectionCode("CER-10"), "registrar", Ct);
        var code = await exhibit.SetAsync(new CollectionCode("CER-42"), "registrar", Ct);

        // The audit uses its parameters, directly reads the code and computes a visit ticket.
        var audit = await visit.ResolveRequiredEntryAsync<AuditCard>(Ct);
        var ticket = await visit.ResolveRequiredEntryAsync<VisitTicket>(Ct);

        // The audit links to the exact records the desk saw.
        Assert.Equal(new[] { label, note1, note2, code, ticket.Id }, audit.InputIds);
        Assert.Contains("CER-42", audit.Value.Value);
    }
}
