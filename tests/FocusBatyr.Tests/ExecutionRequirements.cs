using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed partial class ScopeRequirements
{
    /// <summary>Q1. A fact declared with `Asked` runs only through `AskAsync&lt;T&gt;()`; `GetAsync`, `EnsureAsync` and `ComputeAllAsync` only read its latest version.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Asked))]
    public async Task Only_an_explicit_ask_runs_an_asked_duty()
    {
        // The desk writes replies only on request.
        var calls = 0;
        var turn = Store(duties => duties.Per<Turn>().Asked(() => new Reply(++calls)))
            .Open<Exhibit>().Then<Turn>();

        // Use all passive execution modes before and after an explicit ask.
        Assert.Null(await turn.GetAsync<Reply>(Ct));
        Assert.Equal(new[] { nameof(Reply) }, await turn.EnsureAsync([nameof(Reply)], Ct));
        await turn.ComputeAllAsync(Ct);
        Assert.Equal(0, calls);
        var reply = await turn.AskAsync<Reply>(Ct);
        Assert.Equal(new[] { nameof(Reply) }, await turn.EnsureAsync([nameof(Reply)], Ct));
        await turn.ComputeAllAsync(Ct);

        // The ledger shows only the explicit reply.
        Assert.Equal(new Reply(1), reply);
        Assert.Same(reply, await turn.GetAsync<Reply>(Ct));
        Assert.Equal(1, calls);
    }

    /// <summary>Q2. Every `AskAsync&lt;T&gt;()` runs the duty and appends a new version.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.AskAsync))]
    public async Task Every_explicit_ask_runs_the_duty_and_appends_a_new_version()
    {
        // The desk numbers the replies it writes.
        var calls = 0;
        var store = Store(duties => duties.Per<Turn>().Asked(() => new Reply(++calls)));
        var turn = store.Open<Exhibit>().Then<Turn>();

        // Ask for two replies during the same visit.
        var first = await turn.AskAsync<Reply>(Ct);
        var firstEntry = Assert.IsType<EntryRecord>(turn.Entry<Reply>());
        var second = await turn.AskAsync<Reply>(Ct);
        var secondEntry = Assert.IsType<EntryRecord>(turn.Entry<Reply>());

        // Both replies have separate entries and the second is current.
        Assert.Equal(new Reply(1), first);
        Assert.Equal(new Reply(2), second);
        Assert.NotEqual(firstEntry.Id, secondEntry.Id);
        Assert.Same(first, store.GetEntry(firstEntry.Id).Value);
        Assert.Same(second, await turn.GetAsync<Reply>(Ct));
    }

    /// <summary>M1. `ComputeAllAsync` computes every duty whose floor is in the chain, except asked facts.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ComputeAllAsync))]
    public async Task Compute_all_runs_automatic_duties_on_floors_in_the_chain()
    {
        // The roster covers admission, labels, a separate annex and on-request replies.
        var outsideCalls = 0;
        var askedCalls = 0;
        var museum = Store(duties =>
        {
            duties.Per<Museum>().Fact(() => new Admission(40));
            duties.Per<Exhibit>().Fact(() => new Label("Glazed vessels"));
            duties.Per<Annex>().Fact(() => new Lighting(++outsideCalls));
            duties.Per<Turn>().Asked(() => new Reply(++askedCalls));
        }).Open<Museum>();
        var turn = museum.Then<Exhibit>().Then<Turn>();

        // Run the whole roster for the visit.
        await turn.ComputeAllAsync(Ct);

        // The museum and exhibit have their facts, and the other duties stayed idle.
        Assert.Equal(new Admission(40), turn.Entry<Admission>()?.Value);
        Assert.Equal(new Label("Glazed vessels"), turn.Entry<Label>()?.Value);
        Assert.Equal(0, outsideCalls);
        Assert.Equal(0, askedCalls);
    }

    /// <summary>M2. `EnsureAsync(names)` computes only the named kinds and their inputs, and returns the names it cannot compute: unknown kinds and asked facts.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.EnsureAsync))]
    public async Task Ensure_computes_only_named_kinds_and_inputs_and_returns_unknown_and_asked_names()
    {
        // The guidebook needs the artifact report. Admission and replies are separate work.
        var museum = Store(duties =>
        {
            duties.Per<Exhibit>().Fact(() => new Artifact("Clay"));
            duties.Per<Exhibit>().Fact((Artifact artifact) => new Guidebook(artifact.Material));
            duties.Per<Museum>().Fact(() => new Admission(40));
            duties.Per<Turn>().Asked(() => new Reply(1));
        }).Open<Museum>();
        var turn = museum.Then<Exhibit>().Then<Turn>();

        // Request a guidebook along with an unknown name and an on-request reply.
        var unavailable = await turn.EnsureAsync([nameof(Guidebook), "Map", nameof(Reply)], Ct);

        // The guidebook and its report were filed, and the unsupported names were returned.
        Assert.Equal(new[] { "Map", nameof(Reply) }, unavailable);
        Assert.Equal(new Guidebook("Clay"), turn.Entry<Guidebook>()?.Value);
        Assert.Equal(new Artifact("Clay"), turn.Entry<Artifact>()?.Value);
        Assert.Null(turn.Entry<Admission>());
        Assert.Null(turn.Entry<Reply>());
    }

    /// <summary>M3. `GetAsync&lt;T&gt;()` computes the fact and its inputs on demand and returns it, or `null` when it cannot be computed.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Get_computes_a_fact_and_its_inputs_on_demand_or_returns_null()
    {
        // The cataloger can produce a label from an artifact report.
        var exhibit = Store(duties =>
        {
            duties.Per<Exhibit>().Fact(() => new Artifact("Clay"));
            duties.Per<Exhibit>().Fact((Artifact artifact) => new Label(artifact.Material));
        }).Open<Exhibit>();
        var turn = exhibit.Then<Turn>();

        // Ask for the label and for an admission limit nobody can supply.
        var label = await turn.GetAsync<Label>(Ct);
        var admission = await turn.GetAsync<Admission>(Ct);

        // The cataloger produced the report and label, and admission is unknown.
        Assert.Equal(new Label("Clay"), label);
        Assert.Equal(new Artifact("Clay"), turn.Entry<Artifact>()?.Value);
        Assert.Null(admission);
    }

    /// <summary>M4. `DeclaredKindNames` lists the kinds that compute themselves and leaves out asked facts.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.DeclaredKindNames))]
    public void Declared_kind_names_list_only_automatic_duties()
    {
        // The roster has two automatic duties and one asked duty.
        var store = Store(duties =>
        {
            duties.Per<Museum>().Fact(() => new Admission(40));
            duties.Per<Exhibit>().Fact(() => new Label("Glazed vessels"));
            duties.Per<Turn>().Asked(() => new Reply(1));
        });

        // Read the kinds the roster can perform automatically.
        var kinds = store.DeclaredKindNames.Order();

        // Admission and label are listed, with no reply.
        Assert.Equal(new[] { nameof(Admission), nameof(Label) }, kinds);
    }

    /// <summary>M5. `Entry&lt;T&gt;()` returns the newest visible entry of the kind without computing anything.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Entry))]
    public async Task Entry_reads_the_newest_visible_version_without_computing()
    {
        // The cataloger can write a label, and a visitor is already on the exhibit floor.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() => new Label($"Edition {++calls}"))
            .StaleWhen<VisitorLog>()).Open<Exhibit>();
        var first = exhibit.Then<Turn>();

        // Inspect the empty ledger, then request an edition and publish a replacement.
        Assert.Null(first.Entry<Label>());
        Assert.Equal(0, calls);
        await first.GetAsync<Label>(Ct);
        var replacement = exhibit.Set(new Label("Published label"), "desk");
        exhibit.Say<VisitorLog>("visitor", "Is the published label current?");
        var entry = exhibit.Then<Turn>().Entry<Label>();

        // Inspection finds the latest publication without making the cataloger revise it.
        Assert.Equal(replacement, entry?.Id);
        Assert.Equal(1, calls);
    }

    /// <summary>C1. `Check(given)` without running anything names every required input of a duty or a confirmation check that no staff member computes and that is not in `given`.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Check))]
    public void Check_names_missing_required_inputs_of_duties_and_confirmations_without_running_them()
    {
        // The roster relies on archive material and an inspection light level.
        var calls = 0;
        var store = Store(duties => duties.Per<Exhibit>().Fact((Artifact artifact, Admission? admission) =>
        {
            calls++;
            return new Label(artifact.Material);
        }).ConfirmWith((Lighting lighting) =>
        {
            calls++;
            return lighting.Level > 0;
        }));

        // Audit the roster when the host supplies neither required input.
        var problems = store.Check();

        // The audit identifies where each required input is needed.
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, issue => issue.Contains(nameof(Artifact), StringComparison.Ordinal) &&
            issue.Contains(nameof(Cataloger), StringComparison.Ordinal) && issue.Contains(nameof(Label), StringComparison.Ordinal));
        Assert.Contains(problems, issue => issue.Contains(nameof(Lighting), StringComparison.Ordinal) &&
            issue.Contains("confirmation", StringComparison.Ordinal) && issue.Contains(nameof(Label), StringComparison.Ordinal));
        Assert.Equal(0, calls);
    }

    /// <summary>C3. `Check` names every cycle of duties that need each other.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Check))]
    public void Check_names_each_cycle_among_duties()
    {
        // The label and guidebook depend on each other, and the label and report form another loop.
        var store = Store(duties =>
        {
            duties.Per<Exhibit>().Fact((Guidebook guide, Artifact artifact) => new Label(guide.Text + artifact.Material));
            duties.Per<Exhibit>().Fact((Label label) => new Guidebook(label.Text));
            duties.Per<Exhibit>().Fact((Label label) => new Artifact(label.Text));
        });

        // Audit the dependencies before opening the exhibit.
        var problems = store.Check();

        // The audit finds both loops through the label.
        Assert.Equal(2, problems.Count);
        Assert.All(problems, issue => Assert.Contains(nameof(Label), issue));
        Assert.Contains(problems, issue => issue.Contains(nameof(Guidebook), StringComparison.Ordinal));
        Assert.Contains(problems, issue => issue.Contains(nameof(Artifact), StringComparison.Ordinal));
    }

    /// <summary>C4. `Check` returns nothing when every required input is computed or given.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Check))]
    public void Check_is_empty_when_all_required_inputs_are_computed_or_given()
    {
        // The cataloger computes the label while the archive and installer supply inputs.
        var store = Store(duties =>
        {
            duties.Per<Exhibit>().Fact((Artifact artifact) => new Label(artifact.Material))
                .ConfirmWith((Lighting lighting) => lighting.Level > 0);
            duties.Per<Exhibit>().Fact((Label label) => new Guidebook(label.Text));
        });

        // Audit the roster with the host's two promised inputs.
        var problems = store.Check(typeof(Artifact), typeof(Lighting));

        // The roster has everything it requires.
        Assert.Empty(problems);
    }
}
