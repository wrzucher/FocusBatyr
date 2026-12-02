using ControlBatyr.Requirements;
using Xunit;
using Microsoft.Extensions.Time.Testing;

namespace FocusBatyr.Tests;

public sealed partial class ScopeRequirements
{
    /// <summary>A1. A fact without staleness rules stays fresh on its floor until it is replaced.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Without_staleness_rules_a_fact_remains_fresh_until_replaced()
    {
        // The exhibit has an undated label and a cataloger who can write one.
        var time = new FakeTimeProvider();
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() =>
        {
            calls++;
            return new Label("Catalog label");
        }), time).Open<Exhibit>();

        // The label is used long after filing and then the desk replaces it.
        var original = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        time.Advance(TimeSpan.FromDays(365));
        exhibit.Say<VisitorLog>("visitor", "Is the label still current?");
        var later = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        var replacement = new Label("Published label");
        exhibit.Set(replacement, "desk");

        // The old label lasted until it was replaced.
        Assert.Same(original, later);
        Assert.Same(replacement, await exhibit.Then<Turn>().GetAsync<Label>(Ct));
        Assert.Equal(1, calls);
    }

    /// <summary>A2. A fact declared `StaleAfter(period)` is recomputed when asked for after that period, measured by the store's `TimeProvider`.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.StaleAfter))]
    public async Task A_timed_fact_is_recomputed_after_its_period_on_the_store_clock()
    {
        // The desk updates admission limits once an hour.
        var time = new FakeTimeProvider();
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() => new Admission(++calls * 10))
            .StaleAfter(TimeSpan.FromHours(1)), time).Open<Exhibit>();
        var first = await exhibit.Then<Turn>().GetAsync<Admission>(Ct);

        // Two later visits straddle the renewal time.
        time.Advance(TimeSpan.FromMinutes(59));
        var withinPeriod = await exhibit.Then<Turn>().GetAsync<Admission>(Ct);
        time.Advance(TimeSpan.FromMinutes(2));
        var afterPeriod = await exhibit.Then<Turn>().GetAsync<Admission>(Ct);

        // Only the visit after the period gets a new limit.
        Assert.Equal(new Admission(10), first);
        Assert.Same(first, withinPeriod);
        Assert.Equal(new Admission(20), afterPeriod);
    }

    /// <summary>A3. A fact declared `StaleWhen&lt;T&gt;()` is recomputed when a fact of kind `T` was written after it was last computed or confirmed.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.StaleWhen))]
    public async Task A_new_trigger_fact_recomputes_the_dependent_fact_after_computation_or_confirmation()
    {
        // The label uses the artifact report and can be revalidated without reprinting.
        var reviewed = false;
        var exhibit = Store(duties => duties.Per<Exhibit>()
            .Fact((Artifact artifact) => new Label(artifact.Material))
            .StaleWhen<Artifact>().ConfirmWith(() => reviewed)).Open<Exhibit>();
        exhibit.Set(new Artifact("Clay"), "archive");
        var first = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The first new report prompts a confirmation. The later report requires reprinting.
        reviewed = true;
        exhibit.Set(new Artifact("Clay"), "archive");
        var confirmed = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        reviewed = false;
        var unchanged = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        exhibit.Set(new Artifact("Porcelain"), "archive");
        var revised = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The report used by confirmation is accounted for, and the later report refreshes the label.
        Assert.Equal(new Label("Clay"), first);
        Assert.Same(first, confirmed);
        Assert.Same(first, unchanged);
        Assert.Equal(new Label("Porcelain"), revised);
    }

    /// <summary>A4. A fact declared `StaleWhen&lt;TStream&gt;()` is recomputed when a line was said into the stream after it was last computed or confirmed.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.StaleWhen))]
    public async Task A_new_stream_line_recomputes_the_dependent_fact()
    {
        // The guidebook tracks the number of observations in the exhibit log.
        var exhibit = Store(duties => duties.Per<Exhibit>()
            .Fact((Scope scope) => new Guidebook($"Observations: {scope.Said<VisitorLog>().Count}"))
            .StaleWhen<VisitorLog>()).Open<Exhibit>();
        var first = await exhibit.Then<Turn>().GetAsync<Guidebook>(Ct);

        // An attendant makes a new observation.
        exhibit.Say<VisitorLog>("attendant", "The kiln is open for viewing.");
        var revised = await exhibit.Then<Turn>().GetAsync<Guidebook>(Ct);

        // The reissued guidebook reflects the new log entry.
        Assert.Equal(new Guidebook("Observations: 0"), first);
        Assert.Equal(new Guidebook("Observations: 1"), revised);
    }

    /// <summary>A5. A fact declared `StaleWhen&lt;TStream&gt;(speaker)` is recomputed only after lines of that speaker.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.StaleWhen))]
    public async Task Only_lines_by_the_trigger_speaker_recompute_the_fact()
    {
        // The cataloger revises the guidebook after visitor feedback.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>()
            .Fact(() => new Guidebook($"Edition {++calls}")).StaleWhen<VisitorLog>("visitor")).Open<Exhibit>();
        var first = await exhibit.Then<Turn>().GetAsync<Guidebook>(Ct);

        // An attendant comments, then a visitor leaves feedback.
        exhibit.Say<VisitorLog>("attendant", "The tour is starting.");
        var afterAttendant = await exhibit.Then<Turn>().GetAsync<Guidebook>(Ct);
        exhibit.Say<VisitorLog>("visitor", "Please show the kiln on the map.");
        var afterVisitor = await exhibit.Then<Turn>().GetAsync<Guidebook>(Ct);

        // The book changes only after visitor feedback.
        Assert.Equal(new Guidebook("Edition 1"), first);
        Assert.Same(first, afterAttendant);
        Assert.Equal(new Guidebook("Edition 2"), afterVisitor);
    }

    /// <summary>A6. Staleness looks for newer entries on the fact's floor and above, so every turn sees the same freshness; a trigger kind that lives below the fact's floor is an error that names both kinds and floors.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.StaleWhen))]
    public async Task Freshness_uses_its_floor_and_ancestors_and_rejects_a_lower_trigger_floor()
    {
        // The label follows archive reports. A guidebook incorrectly watches visit lighting.
        var labelCalls = 0;
        var museum = Store(duties =>
        {
            duties.Per<Exhibit>().Fact(() => new Label($"Edition {++labelCalls}")).StaleWhen<Artifact>();
            duties.Per<Exhibit>().Fact(() => new Guidebook("Exhibit guide")).StaleWhen<Lighting>();
            duties.Per<Turn>().Fact(() => new Lighting(3));
        }).Open<Museum>();
        var exhibit = museum.Then<Exhibit>();
        var first = exhibit.Then<Turn>();
        var label = await first.GetAsync<Label>(Ct);
        Assert.NotNull(await first.GetAsync<Guidebook>(Ct));

        // One visit files a local report, and the museum later files an archive report.
        var second = exhibit.Then<Turn>();
        second.Set(new Artifact("Local observation"), "visitor");
        Assert.Same(label, await second.GetAsync<Label>(Ct));
        Assert.Same(label, await exhibit.Then<Turn>().GetAsync<Label>(Ct));
        museum.Set(new Artifact("Archive revision"), "archive");
        Assert.Equal(new Label("Edition 2"), await exhibit.Then<Turn>().GetAsync<Label>(Ct));

        // The first freshness check of the guidebook exposes both incompatible homes.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => second.GetAsync<Guidebook>(Ct));
        Assert.Contains(nameof(Guidebook), error.Message);
        Assert.Contains(nameof(Lighting), error.Message);
        Assert.Contains(nameof(Exhibit), error.Message);
        Assert.Contains(nameof(Turn), error.Message);
    }

    /// <summary>A7. Freshness of a fact is checked at most once per turn.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_fact_is_checked_for_freshness_at_most_once_per_turn()
    {
        // The cataloger has issued the first edition of the label.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>()
            .Fact(() => new Label($"Edition {++calls}")).StaleWhen<VisitorLog>()).Open<Exhibit>();
        var original = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        var review = exhibit.Then<Turn>("review");
        var beforeNote = await review.GetAsync<Label>(Ct);

        // Fresh feedback arrives after the reviewing visit has already read the label.
        review.Say<VisitorLog>("visitor", "The display has changed.");
        var sameVisit = await exhibit.Then<Turn>("review").GetAsync<Label>(Ct);
        var nextVisit = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The reviewing visit uses its prior freshness decision.
        Assert.Same(original, beforeNote);
        Assert.Same(original, sameVisit);
        Assert.Equal(new Label("Edition 2"), nextVisit);
    }

    /// <summary>A8. A stale fact with `ConfirmWith` is checked first; when the check confirms it, a confirmation entry with author and time is written, the value stays, and the duty does not run.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.ConfirmWith))]
    public async Task A_successful_confirmation_keeps_the_fact_and_records_who_checked_it_and_when()
    {
        // The cataloger can extend the label's validity after inspecting the previous text.
        var time = new FakeTimeProvider();
        var computations = 0;
        var checks = 0;
        var store = Store(duties => duties.Per<Exhibit>().Fact(() =>
        {
            computations++;
            return new Label("Glazed vessels");
        }).StaleAfter(TimeSpan.FromHours(1)).ConfirmWith((Label previous) =>
        {
            checks++;
            return previous.Text == "Glazed vessels";
        }), time);
        var exhibit = store.Open<Exhibit>();
        var initial = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        var initialEntry = Assert.IsType<EntryRecord>(exhibit.Entry<Label>());

        // The cataloger checks the old label after its review date.
        time.Advance(TimeSpan.FromHours(2));
        var reviewed = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The ledger records the review and the same label remains in place.
        Assert.Same(initial, reviewed);
        Assert.Equal(initialEntry.Id, exhibit.Entry<Label>()?.Id);
        var confirmation = Assert.IsType<EntryRecord>(store.GetConfirmation(initialEntry.Id));
        Assert.Equal(EntryRole.Confirmation, confirmation.Role);
        Assert.Equal(initialEntry.Id, confirmation.Confirms);
        Assert.Equal(nameof(Cataloger), confirmation.Author);
        Assert.Equal(time.GetUtcNow(), confirmation.CreatedAt);
        Assert.Equal(1, checks);
        Assert.Equal(1, computations);
    }

    /// <summary>A9. When the check does not confirm, the duty runs and receives the previous version.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.ConfirmWith))]
    public async Task An_unsuccessful_confirmation_runs_the_duty_with_the_previous_version()
    {
        // The cataloger revises the label when the quick review cannot confirm it.
        var checks = 0;
        var store = Store(duties => duties.Per<Exhibit>()
            .Fact((Label? previous) => new Label(previous is null ? "Vessel" : previous.Text + " (revised)"))
            .StaleWhen<VisitorLog>().ConfirmWith((Label previous) =>
            {
                checks++;
                return previous.Text.Contains("revised", StringComparison.Ordinal);
            }));
        var exhibit = store.Open<Exhibit>();
        await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        var first = Assert.IsType<EntryRecord>(exhibit.Entry<Label>());

        // A visitor requests a review and the cataloger checks the original.
        exhibit.Say<VisitorLog>("visitor", "Could you clarify the label?");
        var revised = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The check failed and the cataloger used the original wording in the revision.
        Assert.Equal(new Label("Vessel (revised)"), revised);
        Assert.Null(store.GetConfirmation(first.Id));
        Assert.Equal(1, checks);
    }

    /// <summary>A10. A confirmation is not a newer fact: a fact stale when the confirmed kind changes stays fresh.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.StaleWhen))]
    public async Task Confirmation_does_not_stale_a_fact_that_watches_the_confirmed_kind()
    {
        // The guidebook follows label changes. The cataloger can confirm the existing label.
        var guideCalls = 0;
        var store = Store(duties =>
        {
            duties.Per<Exhibit>().Fact(() => new Label("Glazed vessels"))
                .StaleWhen<VisitorLog>().ConfirmWith(() => true);
            duties.Per<Exhibit>().Fact((Label label) => new Guidebook($"Edition {++guideCalls}: {label.Text}"))
                .StaleWhen<Label>();
        });
        var exhibit = store.Open<Exhibit>();
        var first = await exhibit.Then<Turn>().GetAsync<Guidebook>(Ct);
        var label = Assert.IsType<EntryRecord>(exhibit.Entry<Label>());

        // The new log entry leads to confirmation without a new label.
        exhibit.Say<VisitorLog>("visitor", "The label is still accurate.");
        var next = exhibit.Then<Turn>();
        await next.GetAsync<Label>(Ct);
        Assert.NotNull(store.GetConfirmation(label.Id));
        var guide = await next.GetAsync<Guidebook>(Ct);

        // The guidebook is still on the same edition.
        Assert.Same(first, guide);
        Assert.Equal(1, guideCalls);
    }
}
