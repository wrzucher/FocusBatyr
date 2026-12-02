using ControlBatyr.Requirements;
using Xunit;
using Microsoft.Extensions.Time.Testing;

namespace FocusBatyr.Tests;

public sealed partial class ScopeRequirements
{
    /// <summary>D1. The result type of a duty is the kind of fact it computes; asking for that kind runs the duty.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Fact))]
    public async Task Asking_for_a_duty_result_kind_runs_the_duty()
    {
        // The cataloger can write an exhibit label.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() => new Label($"Label {++calls}")))
            .Open<Exhibit>();

        // Request the kind named by the duty's result.
        var label = await exhibit.GetAsync<Label>(Ct);

        // A label was written on request.
        Assert.Equal(new Label("Label 1"), label);
        Assert.Equal(1, calls);
    }

    /// <summary>D2. A required input (`T`) that cannot be read or computed stops the duty: it does not run, and the fact is absent.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Fact))]
    public async Task A_missing_required_input_stops_the_duty_and_leaves_no_fact()
    {
        // The cataloger needs the artifact material before writing a label.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact((Artifact artifact) =>
        {
            calls++;
            return new Label(artifact.Material);
        })).Open<Exhibit>();

        // Ask before the artifact arrives.
        var label = await exhibit.GetAsync<Label>(Ct);

        // There is no label or work in the ledger.
        Assert.Null(label);
        Assert.Null(exhibit.Entry<Label>());
        Assert.Equal(0, calls);
    }

    /// <summary>D3. An optional input (`T?`) that cannot be read or computed arrives as `null`, and the duty runs.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Fact))]
    public async Task A_missing_optional_input_arrives_as_null_and_the_duty_runs()
    {
        // The cataloger can post a placeholder when the artifact is absent.
        var exhibit = Store(duties => duties.Per<Exhibit>()
            .Fact((Artifact? artifact) => new Label(artifact?.Material ?? "Awaiting artifact"))).Open<Exhibit>();

        // Ask before the artifact arrives.
        var label = await exhibit.GetAsync<Label>(Ct);

        // The placeholder is posted.
        Assert.Equal(new Label("Awaiting artifact"), label);
    }

    /// <summary>D4. A parameter of the duty's own kind receives the previous version of the fact, or `null` on the first computation; it is never computed.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Fact))]
    public async Task An_optional_own_kind_receives_the_previous_version_without_computing_it()
    {
        // Each revision extends the existing label if one exists.
        var seen = new List<Label?>();
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact((Label? previous) =>
        {
            seen.Add(previous);
            return new Label(previous is null ? "Vessel" : previous.Text + " (glazed)");
        }).StaleWhen<VisitorLog>()).Open<Exhibit>();

        // Ask twice on separate visits with a log entry between.
        var first = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        exhibit.Say<VisitorLog>("visitor", "The glaze is visible.");
        var second = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // Only the revision received a previous label.
        Assert.Equal(new Label("Vessel"), first);
        Assert.Equal(new Label("Vessel (glazed)"), second);
        Assert.Equal(new Label?[] { null, first }, seen);
    }

    /// <summary>D5. Declaring the own previous version as a required parameter is an error at store creation.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Fact))]
    public void A_required_previous_version_is_rejected_at_store_creation()
    {
        // The cataloger claims a prior label is required for any revision.
        var cataloger = new Cataloger(duties => duties.Per<Exhibit>()
            .Fact((Label previous) => new Label(previous.Text + " (revised)")));

        // Register the cataloger's duties.
        var error = Assert.Throws<InvalidOperationException>(() => new ScopeStore([cataloger]));

        // The error identifies the invalid label duty.
        Assert.Contains(nameof(Label), error.Message);
        Assert.Contains(nameof(Cataloger), error.Message);
    }

    /// <summary>D7. A duty that returns `null` has nothing to say: no fact is written, and the duty is not run again in that turn.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_duty_that_returns_null_writes_nothing_and_runs_once_per_turn()
    {
        // The cataloger has no label for this visit.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() =>
        {
            calls++;
            return (Label?)null;
        })).Open<Exhibit>();
        var turn = exhibit.Then<Turn>();

        // Ask twice on this visit and again on a new visit.
        var first = await turn.GetAsync<Label>(Ct);
        var repeat = await turn.GetAsync<Label>(Ct);
        var next = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // Each visit reached the cataloger once and no label was filed.
        Assert.Null(first);
        Assert.Null(repeat);
        Assert.Null(next);
        Assert.Null(turn.Entry<Label>());
        Assert.Equal(2, calls);
    }

    /// <summary>D8. A fact declared per case is computed once and reused by every turn of the case.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_case_duty_runs_once_and_its_result_is_reused_across_turns()
    {
        // The cataloger maintains one label for the exhibit.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() =>
        {
            calls++;
            return new Label("Glazed vessels");
        })).Open<Exhibit>();

        // The first visit asks for the label, then the next visit asks for it.
        var first = await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        var second = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // Both visits receive the same label from a single filing.
        Assert.Equal(new Label("Glazed vessels"), first);
        Assert.Same(first, second);
        Assert.Equal(1, calls);
    }

    /// <summary>D9. A fact declared per turn is computed once per turn and not seen by the next turn.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_turn_duty_runs_once_per_turn_and_its_value_does_not_reach_the_next_turn()
    {
        // Each visit receives its own numbered reply.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Turn>().Fact(() => new Reply(++calls))).Open<Exhibit>();
        var first = exhibit.Then<Turn>();
        var second = exhibit.Then<Turn>();

        // Ask twice on the first visit, then ask on the next visit.
        Assert.Equal(new Reply(1), await first.GetAsync<Reply>(Ct));
        Assert.Equal(new Reply(1), await first.GetAsync<Reply>(Ct));
        Assert.Null(second.Entry<Reply>());
        Assert.Equal(new Reply(2), await second.GetAsync<Reply>(Ct));

        // Both visits issued one reply apiece.
        Assert.Equal(2, calls);
    }

    /// <summary>D10. A computed fact is written to the floor of its duty, not to the floor where it was asked for.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_computed_fact_is_written_to_its_duty_floor()
    {
        // The exhibit label is maintained by the cataloger.
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() => new Label("Glazed vessels")))
            .Open<Museum>().Then<Exhibit>();
        var turn = exhibit.Then<Turn>();

        // A visitor asks the cataloger for the label.
        await turn.GetAsync<Label>(Ct);

        // The ledger files the label under the exhibit.
        var entry = Assert.IsType<EntryRecord>(exhibit.Entry<Label>());
        Assert.Equal(typeof(Exhibit), entry.Floor);
        Assert.Equal(entry.Id, turn.Entry<Label>()?.Id);
    }

    /// <summary>D11. A fact given below the floor of its duty overrides the duty: the duty does not run.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_given_fact_below_the_duty_floor_overrides_the_duty()
    {
        // The cataloger writes exhibit labels, but the desk has a label for this visit.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() =>
        {
            calls++;
            return new Label("Catalog label");
        })).Open<Exhibit>();
        var turn = exhibit.Then<Turn>();
        var given = new Label("Temporary label");
        turn.Set(given, "desk");

        // Ask for the label during this visit.
        var actual = await turn.GetAsync<Label>(Ct);

        // The desk's label is used without asking the cataloger.
        Assert.Same(given, actual);
        Assert.Equal(0, calls);
    }

    /// <summary>D12. A fact given above the floor of its duty does not override it: the duty computes on its own floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_given_fact_above_the_duty_floor_does_not_override_the_duty()
    {
        // The museum posts a generic label, and the cataloger handles exhibit labels.
        var museum = Store(duties => duties.Per<Exhibit>().Fact(() => new Label("Glazed vessels"))).Open<Museum>();
        museum.Set(new Label("Museum collection"), "desk");
        var exhibit = museum.Then<Exhibit>();

        // A visitor asks for the exhibit's label.
        var actual = await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The cataloger writes the label on the exhibit.
        Assert.Equal(new Label("Glazed vessels"), actual);
        Assert.Equal(new Label("Glazed vessels"), exhibit.Entry<Label>()?.Value);
    }

    /// <summary>D13. A duty whose floor is not in the chain is not run; the kind is only read from the chain.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_duty_cannot_run_outside_its_floor_and_the_kind_is_only_read()
    {
        // The annex has a label duty, while the museum desk has its own label.
        var calls = 0;
        var museum = Store(duties => duties.Per<Annex>().Fact(() =>
        {
            calls++;
            return new Label("Annex collection");
        })).Open<Museum>();
        var given = new Label("Museum collection");
        museum.Set(given, "desk");

        // Ask from a visit with no annex in its chain.
        var actual = await museum.Then<Exhibit>().Then<Turn>().GetAsync<Label>(Ct);

        // Only the desk's label is available.
        Assert.Same(given, actual);
        Assert.Equal(0, calls);
    }

    /// <summary>D14. A duty that returns a task is awaited, and the task's result is the fact.</summary>
    [Fact]
    [Requirement<FloorDuties>(nameof(FloorDuties.Fact))]
    public async Task A_task_returning_duty_is_awaited_and_its_result_is_the_fact()
    {
        // The cataloger files a label after the remote archive replies.
        var archive = new TaskCompletionSource<Label>(TaskCreationOptions.RunContinuationsAsynchronously);
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact((CancellationToken ct) => archive.Task.WaitAsync(ct))).Open<Exhibit>();

        // Ask while the archive response is still pending.
        var pending = exhibit.GetAsync<Label>(Ct);
        Assert.False(pending.IsCompleted);
        archive.SetResult(new Label("Glazed vessels"));

        // The response becomes the exhibit label.
        Assert.Equal(new Label("Glazed vessels"), await pending);
        Assert.Equal(new Label("Glazed vessels"), exhibit.Entry<Label>()?.Value);
    }

    /// <summary>D15. An exception thrown by a duty arrives as `FactException` naming the author and the kind, with the original exception inside.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_duty_exception_names_the_author_and_kind_and_preserves_the_cause()
    {
        // The cataloger cannot reach the archive.
        var archiveError = new InvalidOperationException("Archive unavailable.");
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact(() => Fail())).Open<Exhibit>();

        // Ask for the label that needs the archive.
        var error = await Assert.ThrowsAsync<FactException>(() => exhibit.GetAsync<Label>(Ct));

        // The error identifies the work and keeps the archive failure.
        Assert.Equal(nameof(Cataloger), error.Author);
        Assert.Equal(typeof(Label), error.Kind);
        Assert.Same(archiveError, error.InnerException);
        Assert.Contains(nameof(Cataloger), error.Message);
        Assert.Contains(nameof(Label), error.Message);

        Label Fail() => throw archiveError;
    }

    /// <summary>D16. Two duties that need each other's facts fail with an error naming the kind, instead of hanging.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Mutually_dependent_duties_fail_with_an_error_naming_the_kind()
    {
        // The label and guidebook each wait for the other's text.
        var exhibit = Store(duties =>
        {
            duties.Per<Exhibit>().Fact((Guidebook guide) => new Label(guide.Text));
            duties.Per<Exhibit>().Fact((Label label) => new Guidebook(label.Text));
        }).Open<Exhibit>();

        // Asking for the label detects the loop.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.GetAsync<Label>(Ct));

        // The error names the label as the repeated kind.
        Assert.Contains(nameof(Label), error.Message);
    }

    /// <summary>D17. A computed fact's entry records its author, its source (`From`), the entries it was computed from and the time.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Entry))]
    public async Task A_computed_entry_records_author_source_inputs_and_time()
    {
        // The cataloger writes from an authenticated artifact record.
        var time = new FakeTimeProvider();
        var store = Store(duties => duties.Per<Exhibit>().Fact((Artifact artifact, Scope scope) =>
        {
            var lighting = Assert.IsType<Lighting>(scope.Entry<Lighting>()?.Value);
            return new Label($"{artifact.Material} at level {lighting.Level}");
        }).From("archive://catalog.example/records"), time);
        var exhibit = store.Open<Exhibit>();
        var artifactId = exhibit.Set(new Artifact("Clay"), "archive");
        var lightingId = exhibit.Set(new Lighting(3), "installer");
        time.Advance(TimeSpan.FromHours(1));

        // The cataloger files the exhibit label.
        await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // The exhibit ledger identifies the cataloger and records the basis for the label.
        var entry = Assert.IsType<EntryRecord>(exhibit.Entry<Label>());
        Assert.Equal(nameof(Cataloger), entry.Author);
        Assert.Equal("archive://catalog.example/records", entry.Source);
        Assert.Equal(new[] { artifactId, lightingId }, entry.InputIds);
        Assert.Equal(time.GetUtcNow(), entry.CreatedAt);
    }

    /// <summary>H1. When a duty asked in a turn has nothing to say, the previous version on its floor is hidden for the rest of that turn.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Entry))]
    public async Task A_duty_that_abstains_hides_the_previous_version_for_the_rest_of_the_turn()
    {
        // The original label is withdrawn after a visitor questions its identification.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>()
            .Fact(() => ++calls == 1 ? new Label("Glazed vessels") : null)
            .StaleWhen<VisitorLog>()).Open<Exhibit>();
        var first = exhibit.Then<Turn>();
        await first.GetAsync<Label>(Ct);
        var original = Assert.IsType<EntryRecord>(first.Entry<Label>());

        // On the next visit the cataloger declines to provide a new label.
        var second = exhibit.Then<Turn>("review");
        second.Say<VisitorLog>("visitor", "Are these vessels glazed?");
        Assert.Equal(original.Id, second.Entry<Label>()?.Id);
        Assert.Null(await second.GetAsync<Label>(Ct));

        // Both handles for the reviewing visit hide the label, while the exhibit keeps it.
        Assert.Null(exhibit.Then<Turn>("review").Entry<Label>());
        Assert.Null(await second.GetAsync<Label>(Ct));
        Assert.Equal(original.Id, exhibit.Entry<Label>()?.Id);
        Assert.Equal(2, calls);
    }

    /// <summary>H2. When a duty asked in a turn lacks a required input, the previous version is hidden; if the input appears later in the same turn, asking again runs the duty.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_missing_input_hides_the_previous_version_until_a_retry_can_run()
    {
        // The cataloger uses a material report filed separately for each visit.
        var calls = 0;
        var exhibit = Store(duties => duties.Per<Exhibit>().Fact((Artifact artifact) =>
        {
            calls++;
            return new Label(artifact.Material);
        }).StaleWhen<VisitorLog>()).Open<Exhibit>();
        var first = exhibit.Then<Turn>();
        first.Set(new Artifact("Clay"), "archive");
        await first.GetAsync<Label>(Ct);
        var original = Assert.IsType<EntryRecord>(exhibit.Entry<Label>());

        // The new visit opens with a request to revise the label and no material report.
        var second = exhibit.Then<Turn>();
        second.Say<VisitorLog>("visitor", "Please revise the label.");
        Assert.Null(await second.GetAsync<Label>(Ct));
        Assert.Null(second.Entry<Label>());
        Assert.Equal(original.Id, exhibit.Entry<Label>()?.Id);
        Assert.Equal(1, calls);

        // The report arrives during the visit and the cataloger can file the replacement.
        second.Set(new Artifact("Porcelain"), "archive");
        Assert.Equal(new Label("Porcelain"), await second.GetAsync<Label>(Ct));
        Assert.Equal(new Label("Porcelain"), second.Entry<Label>()?.Value);
        Assert.Equal(2, calls);
    }
}
