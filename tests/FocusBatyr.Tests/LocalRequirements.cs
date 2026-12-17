using System.Reflection;
using System.Reflection.Emit;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class LocalRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>L1. A `[Local]` kind has no home floor. Combining `[Local]` with `[LivesOn&lt;TFloor&gt;]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`, a fluent home floor or a floor-bound `Provide` fails at registration. Setting, confirming, retracting or marking a local kind stale on a floor fails.</summary>
    [Fact]
    [Requirement<LocalAttribute>(nameof(LocalAttribute))]
    public async Task A_local_kind_has_no_home_floor_and_floor_kinds_keep_theirs()
    {
        // The exhibit still issues one shared ticket, and a curator note is explicitly local.
        var log = new DeskLog();
        var locals = new LocalLog();
        await using var services = ProviderMuseum.Build(log, locals: locals);
        var exhibit = ProviderMuseum.Open(services);
        var morning = exhibit.Then<Turn>("morning");
        var afternoon = exhibit.Then<Turn>("afternoon");
        await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);

        // Two visits share the exhibit ticket. The morning visit then posts its own.
        var note = await exhibit.ResolveRequiredAsync<CuratorNote>(Ct);
        var ticket = await morning.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        var shared = await afternoon.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        var overrideId = await morning.SetAsync(new ExhibitTicket(Guid.NewGuid()), "visit desk", Ct);
        var overridden = await morning.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        var stillShared = await afternoon.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);

        // A note cannot be declared local and homed, nor left without either, nor treated as local by default.
        var both = Assert.Throws<FocusConfigurationException>(() => RegisterEmittedKind("LocalAndFloor",
            Attribute(typeof(LocalAttribute)), Attribute(typeof(LivesOnAttribute<Exhibit>))));
        var piled = Assert.Throws<FocusConfigurationException>(() => RegisterEmittedKind("LocalPile",
            Attribute(typeof(LocalAttribute)), Attribute(typeof(AccumulatesAttribute))));
        var expiring = Assert.Throws<FocusConfigurationException>(() => RegisterEmittedKind("LocalExpiry",
            Attribute(typeof(LocalAttribute)),
            Attribute(typeof(StaleAfterAttribute), typeof(int), 60)));
        var cascading = Assert.Throws<FocusConfigurationException>(() => RegisterEmittedKind("LocalCascade",
            Attribute(typeof(LocalAttribute)),
            Attribute(typeof(StaleBehaviorAttribute), typeof(StaleBehavior), StaleBehavior.Cascade)));
        var noAction = Assert.Throws<FocusConfigurationException>(() => RegisterEmittedKind("LocalNoAction",
            Attribute(typeof(LocalAttribute)),
            Attribute(typeof(StaleBehaviorAttribute), typeof(StaleBehavior), StaleBehavior.NoAction)));
        var fluentHome = Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(builder =>
            builder.Kind<CuratorNote>(kind => kind.LivesOn<Exhibit>())));
        var neither = Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(builder =>
            builder.Kind<LooseNote>(kind => kind.Accumulates())));
        var provide = Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(builder =>
            builder.Provide<VisitorView, Exhibit, CuratorNote>((_, _, _, _) => Task.FromResult<CuratorNote?>(null))));

        // The ticket stays on the exhibit. The note was returned once and was never written to a floor.
        Assert.Equal(new CuratorNote("Glazed vessels"), note);
        Assert.Equal(1, locals.Notes);
        Assert.Null(await exhibit.ReadAsync<CuratorNote>(Ct));
        Assert.Equal(ticket.Id, shared.Id);
        Assert.Equal(ticket.Id, stillShared.Id);
        Assert.Equal(ticket.Id, (await exhibit.ReadEntryAsync<ExhibitTicket>(Ct))?.Id);
        Assert.Equal(overrideId, overridden.Id);
        Assert.Equal(1, log.ExhibitTickets);
        await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.SetAsync(new CuratorNote("Floor"), "desk", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.StaleAsync<CuratorNote>("desk", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.ConfirmAsync<CuratorNote>("desk", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.RetractAsync<CuratorNote>("desk", Ct));
        Assert.Contains("LocalAndFloor", both.Message);
        Assert.Contains(nameof(Exhibit), both.Message);
        Assert.Contains("LocalPile", piled.Message);
        Assert.Contains("LocalExpiry", expiring.Message);
        Assert.Contains("LocalCascade", cascading.Message);
        Assert.Contains("LocalNoAction", noAction.Message);
        Assert.Contains(nameof(CuratorNote), fluentHome.Message);
        Assert.Contains(nameof(Exhibit), fluentHome.Message);
        Assert.Contains(nameof(LooseNote), neither.Message);
        Assert.Contains("home floor", neither.Message);
        Assert.Contains(nameof(CuratorNote), provide.Message);
        Assert.Contains("home floor", provide.Message);
    }

    /// <summary>L2. Each provider call has a local area before parameter binding. Typed parameters and `IFacts` look there first, then in the calling local chain up to the first floor provider. A newly computed local result belongs to the requesting call.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_call_keeps_local_facts_for_itself_and_the_providers_it_calls()
    {
        // The exhibit label is the only floor fact. The file is assembled from local notes and a pool.
        var locals = new LocalLog();
        await using var services = ProviderMuseum.Build(locals: locals);
        var exhibit = ProviderMuseum.Open(services);
        await exhibit.SetAsync(new Label("Ceramics"), "installer", Ct);

        // The file asks for a note first, then for a shortlist that must see that note and its own pool.
        var file = await exhibit.ResolveRequiredAsync<CaseFile>(Ct);

        // The note was computed once, and the pool stayed in the shortlist's own area.
        Assert.Equal(new CaseFile("Ceramics", "Ceramics".Length), file);
        Assert.Equal(1, locals.Notes);
        Assert.Equal(1, locals.Pools);
        Assert.Equal(1, locals.Lists);
        Assert.Equal(file, await exhibit.ReadAsync<CaseFile>(Ct));
    }

    /// <summary>L3. After a call returns, its private entries remain reachable by `EntryId` and in `ExplainAsync`. Ordinary reads and sibling calls cannot see them. Resolving a local kind directly from a scope returns it for that operation only.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.ExplainAsync))]
    public async Task Returned_local_entries_remain_reachable_only_by_entry_id()
    {
        // Two desks in one file each conceal the exhibit label, and a screen can show one secret.
        var locals = new LocalLog();
        await using var services = ProviderMuseum.Build(locals: locals);
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);

        // The file is closed. A later request and a direct read look for the secrets again.
        var pair = await exhibit.ResolveRequiredEntryAsync<DeskPair>(Ct);
        var secretsInTheFile = locals.Secrets;
        var first = await store.GetEntryAsync<FirstDesk>(pair.InputIds[0], Ct);
        var second = await store.GetEntryAsync<SecondDesk>(pair.InputIds[1], Ct);
        var firstSecret = Assert.Single(first.InputIds);
        var secondSecret = Assert.Single(second.InputIds);
        var explained = await store.ExplainAsync(pair.Id, Ct);
        var fresh = await exhibit.ResolveRequiredEntryAsync<DeskSecret>(Ct);
        var kept = await exhibit.ReadAsync<DeskSecret>(Ct);
        var another = await exhibit.ResolveRequiredEntryAsync<DeskSecret>(Ct);
        var secretsAfterTwoReads = locals.Secrets;
        var brief = await exhibit.ResolveRequiredEntryAsync<ShownBrief>(Ct);
        var episode = Assert.Single(store.Episodes);
        var shown = Assert.Single(episode.Inputs);

        // Sibling desks hid different secrets. Later reads compute new ones and do not keep them.
        Assert.Equal(2, secretsInTheFile);
        Assert.NotEqual(firstSecret, secondSecret);
        Assert.Contains(firstSecret.Value.ToString(), explained);
        Assert.Contains(secondSecret.Value.ToString(), explained);
        Assert.Contains(nameof(DeskSecret), explained);
        Assert.Equal(new DeskSecret("Glazed vessels"), (await store.GetEntryAsync<DeskSecret>(firstSecret, Ct)).Value);
        Assert.Null(await exhibit.ReadAsync<FirstDesk>(Ct));
        Assert.Null(await exhibit.ReadAsync<SecondDesk>(Ct));
        Assert.Null(await exhibit.ReadAsync<DeskSecret>(Ct));
        Assert.NotEqual(firstSecret, fresh.Id);
        Assert.NotEqual(secondSecret, fresh.Id);
        Assert.Null(kept);
        Assert.NotEqual(fresh.Id, another.Id);
        Assert.Equal(4, secretsAfterTwoReads);
        Assert.Equal(shown.Source, Assert.Single(brief.InputIds));
        Assert.Equal(typeof(VisitorView), episode.View);
        Assert.Contains(shown.Source.Value.ToString(), await store.ExplainAsync(brief.Id, Ct));
        Assert.Contains(nameof(DeskSecret), await store.ExplainAsync(shown.Source, Ct));
        Assert.Null(await exhibit.ReadAsync<DeskSecret>(Ct));
        Assert.Equal(new DeskSecret("Glazed vessels"), (await store.GetEntryAsync<DeskSecret>(shown.Source, Ct)).Value);
    }

    /// <summary>L4. A floor provider sees its own local results and reads floor facts from its home. It cannot inherit the caller's local results.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_floor_fact_ignores_the_local_facts_of_the_call_that_requested_it()
    {
        // The exhibit motto is Clay. Each visit brings its own slip and a motto that must not leak upward.
        var locals = new LocalLog();
        await using var services = ProviderMuseum.Build(locals: locals);
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        var morning = exhibit.Then<Turn>("morning");
        var afternoon = exhibit.Then<Turn>("afternoon");
        var motto = await exhibit.SetAsync(new ExhibitMotto("Clay"), "registrar", Ct);
        await morning.SetAsync(new ExhibitMotto("Morning clay"), "visit desk", Ct);
        await morning.SetAsync(new WishSlip("blue vase"), "visitor", Ct);
        await afternoon.SetAsync(new WishSlip("red bowl"), "visitor", Ct);

        // Each visit writes a brief. The wish is ready before the shared blurb is requested.
        var morningBrief = await morning.ResolveRequiredEntryAsync<TourBrief>(Ct);
        var afternoonBrief = await afternoon.ResolveRequiredEntryAsync<TourBrief>(Ct);
        var blurb = await exhibit.ResolveRequiredEntryAsync<ExhibitBlurb>(Ct);
        var morningWish = Assert.Single(morningBrief.InputIds, id => id != blurb.Id);
        var blurbWish = Assert.Single(blurb.InputIds, id => id != motto);

        // Both visits share the exhibit blurb, which never saw either slip or the visit motto.
        Assert.Equal(new TourBrief("blue vase", "Clay|none"), morningBrief.Value);
        Assert.Equal(new TourBrief("red bowl", "Clay|none"), afternoonBrief.Value);
        Assert.Equal(blurb.Id, (await afternoon.ReadEntryAsync<ExhibitBlurb>(Ct))?.Id);
        Assert.Equal(new ExhibitMotto("Clay"), await exhibit.ReadAsync<ExhibitMotto>(Ct));
        Assert.Equal(new ExhibitMotto("Morning clay"), await morning.ReadAsync<ExhibitMotto>(Ct));
        Assert.NotEqual(morningWish, blurbWish);
        Assert.Equal(new VisitorWish("blue vase"), (await store.GetEntryAsync<VisitorWish>(morningWish, Ct)).Value);
        Assert.Equal(new VisitorWish("none"), (await store.GetEntryAsync<VisitorWish>(blurbWish, Ct)).Value);
        Assert.Equal(1, locals.Blurbs);
        Assert.Equal(3, locals.Wishes);
    }

    /// <summary>L5. `StaleBehavior.Cascade` follows local inputs to the first floor entries. Repeated resolutions reuse the result until a floor input changes, then recompute it once. `InputIds` still refer to the original direct inputs.</summary>
    [Fact]
    [Requirement<Entry<Recommendations>>(nameof(Entry<Recommendations>.InputIds))]
    public async Task Cascade_follows_local_inputs_down_to_the_floor_entries()
    {
        // The exhibit has a lot book of one hundred lots. Only five recommendations should leave the desk.
        var locals = new LocalLog();
        await using var services = ProviderMuseum.Build(locals: locals);
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        var book = await exhibit.SetAsync(new LotBook(Enumerable.Range(1, 100).ToArray()), "registrar", Ct);

        // The visit asks twice, then the registrar replaces the lot book.
        var advice = await visit.ResolveRequiredEntryAsync<Recommendations>(Ct);
        var repeated = await exhibit.ResolveRequiredEntryAsync<Recommendations>(Ct);
        var selection = await store.GetEntryAsync<Selection>(Assert.Single(advice.InputIds), Ct);
        var candidates = await store.GetEntryAsync<Candidates>(Assert.Single(selection.InputIds), Ct);
        var explained = await store.ExplainAsync(advice.Id, Ct);
        var freshBeforeChange = advice.IsStale;
        var candidatesBeforeChange = locals.Candidates;
        var selectionsBeforeChange = locals.Selections;
        var recommendationsBeforeChange = locals.Recommendations;
        var revised = await exhibit.SetAsync(new LotBook(Enumerable.Range(2, 100).ToArray()), "registrar", Ct);
        var stale = await exhibit.ReadEntryAsync<Recommendations>(Ct);
        var next = await visit.ResolveRequiredEntryAsync<Recommendations>(Ct);
        var nextSelection = await store.GetEntryAsync<Selection>(Assert.Single(next.InputIds), Ct);
        var nextCandidates = await store.GetEntryAsync<Candidates>(Assert.Single(nextSelection.InputIds), Ct);

        // The five picks are visible. The hundred candidates stay behind the entry ids until the book changes.
        Assert.Equal(Enumerable.Range(1, 5), advice.Value.Picks);
        Assert.Equal(advice.Id, repeated.Id);
        Assert.Equal(1, candidatesBeforeChange);
        Assert.Equal(1, selectionsBeforeChange);
        Assert.Equal(1, recommendationsBeforeChange);
        Assert.Equal(100, candidates.Value.Lots.Count);
        Assert.Equal(book, Assert.Single(candidates.InputIds));
        Assert.Equal(Enumerable.Range(1, 5), selection.Value.Picks);
        Assert.Null(await visit.ReadAsync<Candidates>(Ct));
        Assert.Null(await visit.ReadAsync<Selection>(Ct));
        Assert.Contains(candidates.Id.Value.ToString(), explained);
        Assert.Contains(selection.Id.Value.ToString(), explained);
        Assert.False(freshBeforeChange);
        Assert.True(stale?.IsStale);
        Assert.NotEqual(advice.Id, next.Id);
        Assert.Equal(Enumerable.Range(2, 5), next.Value.Picks);
        Assert.Equal(2, locals.Candidates);
        Assert.Equal(2, locals.Selections);
        Assert.Equal(2, locals.Recommendations);
        Assert.NotEqual(selection.Id, nextSelection.Id);
        Assert.NotEqual(candidates.Id, nextCandidates.Id);
        Assert.Equal(revised, Assert.Single(nextCandidates.InputIds));
        Assert.Equal(selection.Id, Assert.Single((await store.GetEntryAsync<Recommendations>(advice.Id, Ct)).InputIds));
        Assert.Null(await exhibit.ReadAsync<Selection>(Ct));
    }

    /// <summary>L6. A cycle of local providers throws `FocusCycleException` with the cycle. An intervening floor provider starts its own local chain.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_local_cycle_is_named_and_a_floor_call_may_compute_the_same_kind_again()
    {
        // Two local routes name each other. A floor route may ask for the same marker in a nested call.
        var locals = new LocalLog();
        await using var services = ProviderMuseum.Build(locals: locals);
        var exhibit = ProviderMuseum.Open(services);

        // The exhibit asks for the looping route, then for a floor fact that nests the same local kind.
        var error = await Assert.ThrowsAsync<FocusCycleException>(() => exhibit.ResolveAsync<HopA>(Ct));
        var left = await exhibit.ResolveRequiredAsync<FloorLeft>(Ct);
        var right = await exhibit.ReadAsync<FloorRight>(Ct);

        // The loop is named. The nested floor call completed a second marker instead of reusing the floor.
        Assert.Contains("HopA -> HopB -> HopA", error.Message);
        Assert.Equal(new FloorLeft("m1"), left);
        Assert.Equal(new FloorRight("m2"), right);
        Assert.Equal(2, locals.Markers);
    }

    /// <summary>L7. A local provider reading its own kind receives no previous version. A null result suppresses repeat computation in the same requesting call only.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_missing_local_note_is_checked_once_per_requesting_call()
    {
        var log = new LocalLog();
        await using var services = ProviderMuseum.Build(locals: log);
        var exhibit = ProviderMuseum.Open(services);

        // Each desk asks twice for the same unavailable note.
        var first = await exhibit.ResolveRequiredAsync<NoteCheck>(Ct);
        var second = await exhibit.ResolveRequiredAsync<NoteCheck>(Ct);

        Assert.True(first.Missing);
        Assert.True(second.Missing);
        Assert.Equal(2, log.Attempts);
        Assert.Null(await exhibit.ReadAsync<MissingNote>(Ct));
    }

    /// <summary>L8. Open text lists place local projections after floor projections. The episode records the exact shown text and the local source entry. Passive reads after the call show only stored floor facts.</summary>
    [Fact]
    [Requirement<IFacts<BriefingView>>(nameof(IFacts<BriefingView>.ResolveTextsAsync))]
    public async Task An_open_list_records_the_local_card_after_the_floor_card()
    {
        await using var services = ProviderMuseum.Build();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        var label = await exhibit.SetAsync(new Label("Clay"), "installer", Ct);

        // Local projections sort last even when their explicit order is lower.
        var answer = await exhibit.ResolveRequiredEntryAsync<CuratorBrief>(Ct);
        var episode = Assert.Single(store.Episodes);
        var source = Assert.Single(answer.InputIds, id => id != label);
        var note = await store.GetEntryAsync<CuratorNote>(source, Ct);
        var view = exhibit.As<BriefingView>();
        var passive = await view.ReadTextsAsync(Ct);

        Assert.Equal("Exhibit: Clay | Note: Clay", answer.Value.Text);
        Assert.Equal("Exhibit: Clay", Assert.Single(passive).Value);
        Assert.Equal("Clay", note.Value.Text);
        Assert.Equal([label, source], episode.Inputs.Select(item => item.Source));
        Assert.Equal(["Exhibit: Clay", "Note: Clay"], episode.Inputs.Select(item => item.Text));
        Assert.Equal(["Exhibit: Clay", "Note: Clay"],
            (await view.ResolveTextsAsync(Ct)).Select(text => text.Value));
    }

    private static CustomAttributeBuilder Attribute(Type type, Type? argument = null, object? value = null) =>
        new(type.GetConstructor(argument is null ? Type.EmptyTypes : [argument])!,
            value is null ? [] : [value]);

    private static void RegisterEmittedKind(string name, params CustomAttributeBuilder[] attributes)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("Catalog").DefineType(name, TypeAttributes.Public);
        foreach (var attribute in attributes)
        {
            type.SetCustomAttribute(attribute);
        }

        var scan = typeof(FocusBatyrBuilder).GetMethod(nameof(FocusBatyrBuilder.FactsFromAssemblyOf))!
            .MakeGenericMethod(type.CreateType());
        MuseumFixture.ResolveStore(builder => scan.Invoke(builder, null));
    }
}

internal sealed class LocalLog
{
    internal int Attempts { get; set; }
    internal int Notes { get; set; }
    internal int Pools { get; set; }
    internal int Lists { get; set; }
    internal int Secrets { get; set; }
    internal int Wishes { get; set; }
    internal int Blurbs { get; set; }
    internal int Candidates { get; set; }
    internal int Selections { get; set; }
    internal int Recommendations { get; set; }
    internal int Markers { get; set; }
}

internal sealed record LooseNote(string Text);

[Local]
internal sealed record CuratorNote(string Text);

[Local]
internal sealed record CandidatePool(int Count);

[Local]
internal sealed record Shortlist(string Note, int Count);

[LivesOn<Exhibit>]
internal sealed record CaseFile(string Note, int Count);

[Local]
internal sealed record DeskSecret(string Text);

[Local]
internal sealed record FirstDesk(string Secret);

[Local]
internal sealed record SecondDesk(string Secret);

[LivesOn<Exhibit>]
internal sealed record DeskPair(string First, string Second);

[LivesOn<Exhibit>]
internal sealed record ShownBrief(string Text);

[Local]
internal sealed record VisitorWish(string Text);

[LivesOn<Turn>]
internal sealed record WishSlip(string Text);

[LivesOn<Exhibit>]
internal sealed record ExhibitMotto(string Text);

[LivesOn<Exhibit>]
internal sealed record ExhibitBlurb(string Text);

[LivesOn<Turn>]
internal sealed record TourBrief(string Wish, string Blurb);

[LivesOn<Exhibit>]
internal sealed record LotBook(IReadOnlyList<int> Lots);

[Local]
internal sealed record Candidates(IReadOnlyList<int> Lots);

[Local]
internal sealed record Selection(IReadOnlyList<int> Picks);

[LivesOn<Exhibit>, StaleBehavior(StaleBehavior.Cascade)]
internal sealed record Recommendations(IReadOnlyList<int> Picks);

[Local]
internal sealed record HopA(string Value);

[Local]
internal sealed record HopB(string Value);

[Local]
internal sealed record RouteMarker(string Value);

[LivesOn<Exhibit>]
internal sealed record FloorLeft(string Value);

[LivesOn<Exhibit>]
internal sealed record FloorRight(string Value);

internal sealed class BriefingView : IView;

[Local]
internal sealed record MissingNote;

[Local]
internal sealed record NoteCheck(bool Missing);

[LivesOn<Exhibit>]
internal sealed record CuratorBrief(string Text);

internal sealed class LocalDesk(LocalLog log)
{
    [Provides]
    public async Task<MissingNote?> TryNote(MissingNote? previous, IFacts facts)
    {
        log.Attempts++;
        if (previous is not null || await facts.ResolveAsync<MissingNote>() is not null)
        {
            throw new InvalidOperationException("A local note cannot have a previous version.");
        }

        return null;
    }

    [Provides]
    public async Task<NoteCheck> CheckNote(MissingNote? first, IFacts facts) =>
        new(first is null && await facts.ResolveAsync<MissingNote>() is null);

    [Projects<BriefingView>]
    public Text<Label> LabelCard(Label label) => new($"Exhibit: {label.Text}");

    [Projects<BriefingView>(Order = -1)]
    public Text<CuratorNote> NoteCard(CuratorNote note) => new($"Note: {note.Text}");

    [Provides<BriefingView>]
    public CuratorBrief Summarize(IReadOnlyList<Text> cards) =>
        new(string.Join(" | ", cards.Select(card => card.Value)));

    [Provides]
    public async Task<CuratorNote> WriteNote(Label label, CuratorNote? previous, IFacts facts)
    {
        log.Notes++;
        if (previous is not null || await facts.ReadAsync<CuratorNote>() is not null)
        {
            throw new InvalidOperationException("A local kind has no previous version.");
        }

        return new(label.Text);
    }

    [Provides]
    public CandidatePool Pool(Label label)
    {
        log.Pools++;
        return new(label.Text.Length);
    }

    [Provides]
    public async Task<Shortlist> List(CuratorNote note, CandidatePool pool, IFacts facts)
    {
        log.Lists++;
        var notes = log.Notes;
        var pools = log.Pools;
        var seen = await facts.ResolveAsync<CuratorNote>();
        var again = await facts.ResolveAsync<CandidatePool>();
        if (seen != note || again != pool || log.Notes != notes || log.Pools != pools)
        {
            throw new InvalidOperationException("The shortlist did not reuse the call's local facts.");
        }

        return new(note.Text, pool.Count);
    }

    [Provides]
    public CaseFile File(CuratorNote note, Shortlist list) => new(note.Text, list.Count);

    [Provides]
    public DeskSecret Conceal(Label label)
    {
        log.Secrets++;
        return new(label.Text);
    }

    [Provides]
    public FirstDesk OpenFirst(DeskSecret secret) => new(secret.Text);

    [Provides]
    public async Task<SecondDesk> OpenSecond(IFacts facts)
    {
        var secret = await facts.ResolveAsync<DeskSecret>();
        return new(secret?.Text ?? "missing");
    }

    [Provides]
    public DeskPair Pair(FirstDesk first, SecondDesk second) => new(first.Secret, second.Secret);

    [Projects<VisitorView>]
    public DeskSecret ShowSecret(DeskSecret secret) => secret;

    [Provides<VisitorView>]
    public ShownBrief Brief(DeskSecret secret) => new(secret.Text);

    [Provides]
    public VisitorWish Wish(WishSlip? slip)
    {
        log.Wishes++;
        return new(slip?.Text ?? "none");
    }

    [Provides]
    public async Task<ExhibitBlurb> Describe(ExhibitMotto motto, IFacts facts)
    {
        log.Blurbs++;
        var wish = await facts.ResolveAsync<VisitorWish>();
        return new($"{motto.Text}|{wish?.Text ?? "catalog"}");
    }

    [Provides]
    public TourBrief Brief(VisitorWish wish, ExhibitBlurb blurb) => new(wish.Text, blurb.Text);

    [Provides]
    public Candidates Gather(LotBook book)
    {
        log.Candidates++;
        return new(book.Lots);
    }

    [Provides]
    public Selection Choose(Candidates candidates)
    {
        log.Selections++;
        return new(candidates.Lots.Take(5).ToArray());
    }

    [Provides]
    public Recommendations Recommend(Selection selection)
    {
        log.Recommendations++;
        return new(selection.Picks);
    }

    [Provides]
    public HopA Hop(HopB other) => new(other.Value);

    [Provides]
    public async Task<HopB> HopBack(IFacts facts)
    {
        await facts.ResolveAsync<HopA>();
        return new("b");
    }

    [Provides]
    public async Task<RouteMarker> Mark(IFacts facts)
    {
        var call = ++log.Markers;
        if (call == 1)
        {
            await facts.ResolveAsync<FloorRight>();
        }

        return new("m" + call);
    }

    [Provides]
    public FloorRight ToRight(RouteMarker marker) => new(marker.Value);

    [Provides]
    public FloorLeft ToLeft(RouteMarker marker) => new(marker.Value);
}
