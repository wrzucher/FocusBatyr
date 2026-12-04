using System.Reflection;
using System.Reflection.Emit;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class FloorRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>F1. Floor nesting is declared in types (`IFloor` for a root, `IFloor&lt;TParent&gt;` for a nested floor); an unregistered parent floor or a cycle in floor types fails at registration.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.FloorsFromAssemblyOf))]
    public void Floor_registration_enforces_declared_parents_and_rejects_cycles()
    {
        // The museum defines its normal exhibit hierarchy and two invalid extensions.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("local");
        var remoteMuseum = NewModule("MuseumExtension").DefineType("RemoteMuseum", TypeAttributes.Public);
        remoteMuseum.AddInterfaceImplementation(typeof(IFloor));
        var remoteMuseumType = remoteMuseum.CreateType();
        var annexExtension = NewModule("AnnexExtension");
        var annex = annexExtension.DefineType("Annex", TypeAttributes.Public);
        annex.AddInterfaceImplementation(typeof(IFloor<>).MakeGenericType(remoteMuseumType));
        var cycleExtension = NewModule("CycleExtension");
        var wing = cycleExtension.DefineType("Wing", TypeAttributes.Public);
        wing.AddInterfaceImplementation(typeof(IFloor<>).MakeGenericType(wing));
        var annexType = annex.CreateType();
        var wingType = wing.CreateType();

        // The exhibit accepts a visit. Separate registrations check each invalid extension.
        var exhibit = museum.Then<Exhibit>("ceramics");
        exhibit.Then<Turn>("morning");
        var missing = Assert.Throws<FocusConfigurationException>(() => RegisterFloors(annexType));
        var cycle = Assert.Throws<FocusConfigurationException>(() => RegisterFloors(wingType));

        // The errors identify the floors involved, and a visit cannot bypass its exhibit.
        Assert.Contains("Annex", missing.Message);
        Assert.Contains(remoteMuseumType.Name, missing.Message);
        Assert.Contains("Wing -> Wing", cycle.Message);
        Assert.Throws<InvalidOperationException>(() => museum.Then<Turn>("morning"));
        Assert.Throws<InvalidOperationException>(() => store.Open<Exhibit>("ceramics"));
    }

    /// <summary>F2. Opening a floor with the same type and key (`Open&lt;TFloor&gt;(key)` / `Then&lt;TFloor&gt;(key)`) under the same parent accesses the same floor: a fact written through one scope handle is read through the other.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.Then))]
    public async Task The_same_floor_type_key_and_parent_share_facts()
    {
        // Two desks open the same museum and exhibit by key.
        using var services = MuseumFixture.BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var first = store.Open<Museum>("local").Then<Exhibit>("ceramics");
        var second = store.Open<Museum>("local").Then<Exhibit>("ceramics");
        var touring = store.Open<Museum>("touring").Then<Exhibit>("ceramics");
        var archive = store.Open<Museum>("local").Then<ArchiveRoom>("ceramics");

        // The installer labels the local exhibit.
        await first.SetAsync(new Label("Glazed vessels"), "installer", Ct);

        // The label appears only on handles for that exhibit.
        Assert.Equal(new Label("Glazed vessels"), await second.ReadAsync<Label>(Ct));
        Assert.Null(await touring.ReadAsync<Label>(Ct));
        Assert.Null(await archive.ReadAsync<Label>(Ct));
    }

    /// <summary>F3. `NextAsync&lt;TFloor&gt;()` opens the next sequential key under that parent (`turn-01`, `turn-02`, and so on).</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.NextAsync))]
    public async Task Next_opens_sequential_keys_under_each_parent()
    {
        // Two exhibits start tracking visits.
        using var services = MuseumFixture.BuildServices();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var ceramics = museum.Then<Exhibit>("ceramics");
        var textiles = museum.Then<Exhibit>("textiles");

        // The desks record visits in each exhibit.
        await (await ceramics.NextAsync<Turn>(Ct)).SetAsync(new Label("First ceramics visit"), "desk", Ct);
        await (await ceramics.NextAsync<Turn>(Ct)).SetAsync(new Label("Second ceramics visit"), "desk", Ct);
        await (await textiles.NextAsync<Turn>(Ct)).SetAsync(new Label("First textiles visit"), "desk", Ct);

        // The numbered keys reopen the visits in each exhibit's own sequence.
        Assert.Equal(new Label("First ceramics visit"), await ceramics.Then<Turn>("turn-01").ReadAsync<Label>(Ct));
        Assert.Equal(new Label("Second ceramics visit"), await ceramics.Then<Turn>("turn-02").ReadAsync<Label>(Ct));
        Assert.Equal(new Label("First textiles visit"), await textiles.Then<Turn>("turn-01").ReadAsync<Label>(Ct));
    }

    /// <summary>F4. A fact written on a floor is visible from that floor and every floor below it, and never from its parent or a sibling floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadAsync))]
    public async Task A_fact_is_visible_only_on_its_floor_and_descendants()
    {
        // Two exhibits share the museum.
        using var services = MuseumFixture.BuildServices();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var ceramics = museum.Then<Exhibit>("ceramics");
        var textiles = museum.Then<Exhibit>("textiles");

        // The installer places a label in the ceramics exhibit.
        var label = new Label("Glazed vessels");
        await ceramics.SetAsync(label, "installer", Ct);

        // The exhibit and its visitors can see the label.
        Assert.Equal(label, await ceramics.ReadAsync<Label>(Ct));
        Assert.Equal(label, await ceramics.Then<Turn>("morning").ReadAsync<Label>(Ct));
        Assert.Null(await museum.ReadAsync<Label>(Ct));
        Assert.Null(await textiles.ReadAsync<Label>(Ct));
    }

    /// <summary>F5. When several floors of a chain hold active entries of the same single-value kind, the floor nearest to the reader wins.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadAsync))]
    public async Task The_nearest_floor_wins_for_a_single_value_kind()
    {
        // An exhibit posts its own label before the museum updates its general label.
        using var services = MuseumFixture.BuildServices();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var exhibit = museum.Then<Exhibit>("ceramics");
        await exhibit.SetAsync(new Label("Glazed vessels"), "exhibit desk", Ct);
        await museum.SetAsync(new Label("Museum collection"), "front desk", Ct);

        // A visitor reads the label during a visit.
        var label = await exhibit.Then<Turn>("morning").ReadAsync<Label>(Ct);

        // The nearest label applies even though the museum label was written later.
        Assert.Equal(new Label("Glazed vessels"), label);
    }

    /// <summary>F6. `At&lt;TFloor&gt;()` returns the chain cut at `TFloor`; requesting a floor type not present in the chain throws an error.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.At))]
    public async Task At_cuts_the_chain_and_rejects_a_floor_outside_it()
    {
        // The exhibit and its current visit carry separate labels.
        using var services = MuseumFixture.BuildServices();
        var exhibit = services.GetRequiredService<ScopeStore>().Open<Museum>("local").Then<Exhibit>("ceramics");
        var exhibitLabel = await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);
        var visit = exhibit.Then<Turn>("morning");
        await visit.SetAsync(new Label("Visit notes"), "desk", Ct);

        // From the visit, go back to its exhibit and try to reach the archive.
        var cut = visit.At<Exhibit>();
        var missing = Assert.Throws<InvalidOperationException>(() => visit.At<ArchiveRoom>());

        // The cut sees the exhibit label, and the error identifies the missing archive.
        Assert.Equal(exhibitLabel, (await cut.ReadEntryAsync<Label>(Ct))?.Id);
        Assert.Contains(nameof(ArchiveRoom), missing.Message);
    }

    private static ModuleBuilder NewModule(string name) =>
        AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run).DefineDynamicModule(name);

    private static void RegisterFloors(Type marker)
    {
        var scan = typeof(FocusBatyrBuilder).GetMethod(nameof(FocusBatyrBuilder.FloorsFromAssemblyOf))!
            .MakeGenericMethod(marker);
        var collection = new ServiceCollection().AddFocusBatyr(builder => scan.Invoke(builder, null));
        using var services = collection.BuildServiceProvider();
        services.GetRequiredService<ScopeStore>();
    }
}
