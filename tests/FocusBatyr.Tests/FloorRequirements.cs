using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed partial class ScopeRequirements
{
    /// <summary>F1. Opening a floor with the same type and key under the same parent returns the same floor: a fact given through one handle is read through the other.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Then))]
    public async Task Opening_the_same_key_under_the_same_parent_reuses_the_floor()
    {
        // Two handles open the same exhibit in the museum.
        var store = new ScopeStore([]);
        var first = store.Open<Museum>("museum").Then<Exhibit>("ceramics");
        var second = store.Open<Museum>("museum").Then<Exhibit>("ceramics");

        // The installer puts up the label through the first handle.
        first.Set(new Label("Glazed vessels"), "installer");

        // The second handle sees the installed label.
        Assert.Equal(new Label("Glazed vessels"), await second.GetAsync<Label>(Ct));
    }

    /// <summary>F2. Opening a floor without a key opens the next one under that parent: `turn-01`, `turn-02`, and so on.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Then))]
    public async Task Unkeyed_floors_open_with_successive_keys_under_each_parent()
    {
        // Two exhibits receive their first visits.
        var museum = new ScopeStore([]).Open<Museum>();
        var ceramics = museum.Then<Exhibit>("ceramics");
        var textiles = museum.Then<Exhibit>("textiles");

        // Each visit records its own label.
        ceramics.Then<Turn>().Set(new Label("First ceramics visit"), "desk");
        ceramics.Then<Turn>().Set(new Label("Second ceramics visit"), "desk");
        textiles.Then<Turn>().Set(new Label("First textiles visit"), "desk");

        // The desk can find the visits by their assigned keys.
        Assert.Equal(new Label("First ceramics visit"), await ceramics.Then<Turn>("turn-01").GetAsync<Label>(Ct));
        Assert.Equal(new Label("Second ceramics visit"), await ceramics.Then<Turn>("turn-02").GetAsync<Label>(Ct));
        Assert.Equal(new Label("First textiles visit"), await textiles.Then<Turn>("turn-01").GetAsync<Label>(Ct));
    }

    /// <summary>F3. A fact given on a floor is read from every floor below it.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_fact_is_visible_on_every_descendant_floor()
    {
        // The museum posts its admission limit.
        var museum = new ScopeStore([]).Open<Museum>();
        museum.Set(new Admission(40), "desk");

        // Read the limit from the exhibit and from its visit.
        var exhibit = museum.Then<Exhibit>();
        var turn = exhibit.Then<Turn>();

        // Both see the museum limit.
        Assert.Equal(new Admission(40), await exhibit.GetAsync<Admission>(Ct));
        Assert.Equal(new Admission(40), await turn.GetAsync<Admission>(Ct));
    }

    /// <summary>F4. When several floors of a chain hold the same kind, the one nearest to the reader wins.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task The_nearest_floor_wins_when_several_floors_have_the_kind()
    {
        // The museum and its exhibit post their own capacity.
        var museum = new ScopeStore([]).Open<Museum>();
        museum.Set(new Admission(40), "desk");
        var exhibit = museum.Then<Exhibit>();
        exhibit.Set(new Admission(8), "exhibit desk");

        // Ask during a visit to the exhibit.
        var admission = await exhibit.Then<Turn>().GetAsync<Admission>(Ct);

        // The exhibit capacity applies.
        Assert.Equal(new Admission(8), admission);
    }

    /// <summary>F5. A fact given on a floor is not read from its parent or from a sibling floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_fact_is_invisible_to_its_parent_and_sibling()
    {
        // Two exhibits share the museum.
        var museum = new ScopeStore([]).Open<Museum>();
        var ceramics = museum.Then<Exhibit>("ceramics");
        var textiles = museum.Then<Exhibit>("textiles");

        // Only the ceramics exhibit installs a label.
        ceramics.Set(new Label("Glazed vessels"), "installer");

        // The museum and textiles exhibit have no such label.
        Assert.Null(await museum.GetAsync<Label>(Ct));
        Assert.Null(await textiles.GetAsync<Label>(Ct));
    }

    /// <summary>F6. `At&lt;TFloor&gt;()` returns the chain cut at the nearest floor of that type; a floor type not in the chain is an error.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.At))]
    public void Cutting_the_chain_uses_the_nearest_floor_and_rejects_an_absent_floor()
    {
        // An exhibit and its alcove have separate labels.
        var exhibit = new ScopeStore([]).Open<Museum>().Then<Exhibit>();
        exhibit.Set(new Label("Ceramics"), "installer");
        var alcove = exhibit.Then<Exhibit>();
        var alcoveLabel = alcove.Set(new Label("Small vessels"), "installer");
        var turn = alcove.Then<Turn>();
        turn.Set(new Label("Visit notes"), "desk");

        // Walk back to the nearest exhibit.
        var nearest = turn.At<Exhibit>();

        // Its label is the alcove label, and the chain contains no annex.
        Assert.Equal(alcoveLabel, nearest.Entry<Label>()?.Id);
        Assert.Throws<InvalidOperationException>(() => turn.At<Annex>());
    }

    /// <summary>F7. Giving a fact again appends a newer version; reads return the newest, and the older one is still reachable by its entry ID.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Set))]
    public async Task Giving_a_fact_again_appends_a_version_and_preserves_the_old_entry()
    {
        // The exhibit initially admits eight visitors.
        var store = new ScopeStore([]);
        var exhibit = store.Open<Museum>().Then<Exhibit>();
        var first = exhibit.Set(new Admission(8), "desk");

        // The desk raises the limit.
        var second = exhibit.Set(new Admission(12), "desk");

        // Reads use the revised limit, and the original remains in the ledger.
        Assert.NotEqual(first, second);
        Assert.Equal(new Admission(12), await exhibit.GetAsync<Admission>(Ct));
        Assert.Equal(new Admission(8), store.GetEntry(first).Value);
    }

    /// <summary>S1. A stream type names its floor (`IStream&lt;Case&gt;`): a line said from a turn is written to the case and is read by the next turn of the case.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Say))]
    public void A_stream_line_lives_on_its_declared_floor_and_reaches_the_next_turn()
    {
        // The exhibit keeps a log across visits.
        var store = new ScopeStore([]);
        var exhibit = store.Open<Museum>().Then<Exhibit>();

        // A visitor speaks in the first turn.
        var line = exhibit.Then<Turn>().Say<VisitorLog>("visitor", "Where is the kiln?");

        // The entry belongs to the exhibit and the next visitor can read it.
        Assert.Equal(typeof(Exhibit), store.GetEntry(line).Floor);
        Assert.Equal(("visitor", (object)"Where is the kiln?"), Assert.Single(exhibit.Then<Turn>().Said<VisitorLog>()));
    }

    /// <summary>S2. Lines are read back in the order they were said, each with its speaker.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Said))]
    public void Stream_lines_keep_their_order_and_speakers()
    {
        // The exhibit log starts empty.
        var turn = new ScopeStore([]).Open<Museum>().Then<Exhibit>().Then<Turn>();

        // A visitor asks and the attendant answers.
        turn.Say<VisitorLog>("visitor", "Where is the kiln?");
        turn.Say<VisitorLog>("attendant", "Past the entrance.");

        // The transcript preserves both turns of speech.
        Assert.Equal(
            [("visitor", (object)"Where is the kiln?"), ("attendant", (object)"Past the entrance.")],
            turn.Said<VisitorLog>());
    }

    /// <summary>S3. Saying a line into a stream whose floor is not in the chain is an error.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Say))]
    public void Saying_a_line_requires_the_stream_floor_in_the_chain()
    {
        // The front desk has opened no exhibit.
        var museum = new ScopeStore([]).Open<Museum>();

        // The desk attempts to address an exhibit log.
        var error = Assert.Throws<InvalidOperationException>(() => museum.Say<VisitorLog>("visitor", "Where is the kiln?"));

        // The error identifies the log and its missing home.
        Assert.Contains(nameof(VisitorLog), error.Message);
        Assert.Contains(nameof(Exhibit), error.Message);
    }

    /// <summary>T1. Staff is registered once, when the store is created; opening floors and turns does not register it again.</summary>
    [Fact]
    [Requirement<Staff>(nameof(Staff.Declare))]
    public async Task Staff_is_registered_once_when_the_store_is_created()
    {
        // The cataloger counts visits to the duty roster.
        var declarations = 0;
        var store = Store(duties =>
        {
            declarations++;
            duties.Per<Turn>().Fact(() => new Label("Glazed vessels"));
        });

        // Opening and using two turns does not require a new roster.
        var exhibit = store.Open<Museum>().Then<Exhibit>();
        await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        await exhibit.Then<Turn>().GetAsync<Label>(Ct);

        // Only the store creation registered the cataloger.
        Assert.Equal(1, declarations);
    }

    /// <summary>T2. The author of a computed fact is the staff member that declared its duty, named by its type name.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task The_declaring_staff_type_is_the_computed_fact_author()
    {
        // The cataloger is responsible for labels.
        var turn = Store(duties => duties.Per<Turn>().Fact(() => new Label("Glazed vessels")))
            .Open<Museum>().Then<Turn>();

        // Ask the cataloger for a label.
        await turn.GetAsync<Label>(Ct);

        // The ledger credits the cataloger.
        Assert.Equal(nameof(Cataloger), turn.Entry<Label>()?.Author);
    }

    /// <summary>T3. Two staff members declaring the same kind is an error at store creation that names both.</summary>
    [Fact]
    [Requirement<Staff>(nameof(Staff.Declare))]
    public void Store_creation_rejects_two_authors_for_one_kind_and_names_them()
    {
        // The cataloger and registrar both claim the label.
        var cataloger = new Cataloger(duties => duties.Per<Exhibit>().Fact(() => new Label("Ceramics")));
        var registrar = new Registrar(duties => duties.Per<Turn>().Fact(() => new Label("Textiles")));

        // Creating the roster exposes the overlap.
        var error = Assert.Throws<InvalidOperationException>(() => new ScopeStore([cataloger, registrar]));

        // The roster identifies both claimants and the kind.
        Assert.Contains(nameof(Cataloger), error.Message);
        Assert.Contains(nameof(Registrar), error.Message);
        Assert.Contains(nameof(Label), error.Message);
    }

    /// <summary>T4. Two kinds with the same type name in different namespaces is an error at store creation.</summary>
    [Fact]
    [Requirement<Staff>(nameof(Staff.Declare))]
    public void Store_creation_rejects_kinds_with_the_same_name_in_different_namespaces()
    {
        // The archive and gallery have separate inventory formats.
        var cataloger = new Cataloger(duties => duties.Per<Exhibit>().Fact(() => new Archive.Inventory()));
        var registrar = new Registrar(duties => duties.Per<Exhibit>().Fact(() => new Gallery.Inventory()));

        // Creating the roster exposes the shared kind name.
        var error = Assert.Throws<InvalidOperationException>(() => new ScopeStore([cataloger, registrar]));

        // The report identifies the two inventory formats.
        Assert.Contains(typeof(Archive.Inventory).FullName!, error.Message);
        Assert.Contains(typeof(Gallery.Inventory).FullName!, error.Message);
    }
}
