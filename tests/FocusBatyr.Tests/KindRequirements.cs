using System.Reflection;
using System.Reflection.Emit;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class KindRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>K1. Every non-local fact kind declares its home floor and options (`[LivesOn&lt;TFloor&gt;]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`) via attributes, fluent `Kind&lt;T&gt;(...)`, or both when identical; a non-local kind without a home floor or with conflicting declarations fails at registration.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.Kind))]
    public async Task A_kind_needs_a_home_and_matching_options_when_declared_twice()
    {
        // The museum keeps permanent catalog notes and a conservation status that can expire.
        var staleness = TimeSpan.FromMinutes(1);
        using var services = MuseumFixture.BuildServices(builder => builder
            .Kind<CatalogNote>(kind => kind.LivesOn<Exhibit>().Accumulates())
            .Kind<ConservationStatus>(kind => kind.LivesOn<Exhibit>().StaleAfter(staleness).Cascade())
            .Kind<Archive.Inventory>(kind => kind.LivesOn<Museum>()));
        var exhibit = services.GetRequiredService<ScopeStore>().Open<Museum>("local").Then<Exhibit>("ceramics");
        var inventory = new Archive.Inventory("CER-42");

        // The catalog accepts its declarations and rejects conflicting options or lifecycle rules on a log.
        await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);
        await exhibit.SetAsync(new CatalogNote("On display"), "registrar", Ct);
        await exhibit.SetAsync(new ConservationStatus("Reviewed"), "registrar", Ct);
        await exhibit.SetAsync(inventory, "registrar", Ct);
        var missing = Assert.Throws<FocusConfigurationException>(() =>
            MuseumFixture.ResolveStore(builder => builder.Kind<Archive.Inventory>(kind => kind.Accumulates())));
        (Action<FocusBatyrBuilder> Configure, string Kind)[] invalidDeclarations =
        [
            (builder => builder.Kind<ConservationStatus>(kind => kind.LivesOn<Museum>().StaleAfter(staleness).Cascade()),
                nameof(ConservationStatus)),
            (builder => builder.Kind<CatalogNote>(kind => kind.LivesOn<Exhibit>()), nameof(CatalogNote)),
            (builder => builder.Kind<ConservationStatus>(kind =>
                kind.LivesOn<Exhibit>().StaleAfter(TimeSpan.FromSeconds(61)).Cascade()), nameof(ConservationStatus)),
            (builder => builder.Kind<ConservationStatus>(kind => kind.LivesOn<Exhibit>().StaleAfter(staleness)),
                nameof(ConservationStatus)),
            (builder => builder.Kind<Gallery.Inventory>(kind => kind.LivesOn<Exhibit>().Accumulates().StaleAfter(staleness)),
                typeof(Gallery.Inventory).FullName!),
            (builder => builder.Kind<Gallery.Inventory>(kind => kind.LivesOn<Exhibit>().Accumulates().Cascade()),
                typeof(Gallery.Inventory).FullName!)
        ];
        var expiringLog = Assert.Throws<FocusConfigurationException>(() =>
            RegisterAttributedLog("ExpiringLog", typeof(StaleAfterAttribute), typeof(int), 60));
        var cascadingLog = Assert.Throws<FocusConfigurationException>(() =>
            RegisterAttributedLog("CascadingLog", typeof(StaleBehaviorAttribute), typeof(StaleBehavior), StaleBehavior.Cascade));
        var computedLog = Assert.Throws<FocusConfigurationException>(() =>
            ProviderMuseum.RegisterCatalog(typeof(CatalogNote), [], "CatalogNoteDesk"));

        // Every registration either supports its declared kind or identifies the invalid kind.
        Assert.Equal(new Label("Glazed vessels"), await exhibit.ReadAsync<Label>(Ct));
        Assert.Equal(new CatalogNote("On display"), Assert.Single(await exhibit.ReadAllAsync<CatalogNote>(Ct)).Value);
        Assert.Equal(new ConservationStatus("Reviewed"), await exhibit.ReadAsync<ConservationStatus>(Ct));
        Assert.Equal(inventory, await exhibit.ReadAsync<Archive.Inventory>(Ct));
        Assert.Contains(typeof(Archive.Inventory).FullName!, missing.Message);
        foreach (var (configure, kind) in invalidDeclarations)
        {
            var error = Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(configure));
            Assert.Contains(kind, error.Message);
        }

        Assert.Contains("ExpiringLog", expiringLog.Message);
        Assert.Contains("CascadingLog", cascadingLog.Message);
        Assert.Contains("CatalogNoteDesk", computedLog.Message);
        Assert.Contains(nameof(CatalogNote), computedLog.Message);
    }

    /// <summary>K2. Two fact kinds sharing the same simple type name across different namespaces fail at registration.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.Kind))]
    public void Kinds_with_the_same_simple_name_in_different_namespaces_are_rejected()
    {
        // The exhibit and archive keep distinct inventory formats with the same name.
        var services = new ServiceCollection();

        // The museum attempts to register both inventories.
        services.AddFocusBatyr(builder => builder
            .FloorsFromAssemblyOf<Museum>()
            .Kind<Archive.Inventory>(kind => kind.LivesOn<Museum>())
            .Kind<Gallery.Inventory>(kind => kind.LivesOn<Exhibit>()));
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<FocusConfigurationException>(() => provider.GetRequiredService<ScopeStore>());

        // The error identifies both inventory formats.
        Assert.Contains(typeof(Archive.Inventory).FullName!, error.Message);
        Assert.Contains(typeof(Gallery.Inventory).FullName!, error.Message);
    }

    /// <summary>K3. `scope.SetAsync` writes the fact directly to `scope`'s own floor, never mutating a parent floor.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.SetAsync))]
    public async Task Setting_a_fact_writes_to_the_current_floor_only()
    {
        // The museum publishes a label on the kind's home floor.
        using var services = MuseumFixture.BuildServices();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var original = await museum.SetAsync(new Label("Museum collection"), "desk", Ct);
        var exhibit = museum.Then<Exhibit>("ceramics");

        // The exhibit posts a local label of the same kind.
        var local = await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);

        // The exhibit has its own entry while the museum keeps its original.
        Assert.Equal(local, (await exhibit.ReadEntryAsync<Label>(Ct))?.Id);
        Assert.Equal(original, (await museum.ReadEntryAsync<Label>(Ct))?.Id);
    }

    /// <summary>K4. Setting a single-value kind on a floor again appends a newer version on that floor; reads return the newest version, while older versions remain reachable by `EntryId`.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.SetAsync))]
    public async Task Setting_a_single_value_replaces_the_visible_version_and_preserves_history()
    {
        // The receiving desk puts up its first label using the museum clock.
        var initialTime = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var clock = new MuseumClock(initialTime);
        using var services = MuseumFixture.BuildServices(clock: clock);
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("local");
        var originalId = await museum.SetAsync(new Label("Receiving"), "desk", Ct);

        // The installer revises the label later.
        clock.Now = initialTime.AddMinutes(15);
        var newId = await museum.SetAsync(new Label("Collection receiving"), "installer", Ct);
        var latest = await museum.ReadEntryAsync<Label>(Ct);
        var original = await store.GetEntryAsync<Label>(originalId, Ct);

        // The current label changed, and both versions retain their write metadata.
        Assert.NotEqual(originalId, newId);
        Assert.Equal(newId, latest?.Id);
        Assert.Equal(new Label("Collection receiving"), await museum.ReadAsync<Label>(Ct));
        Assert.Equal(clock.Now, latest?.CreatedAt);
        Assert.Equal("installer", latest?.Author);
        Assert.Equal(originalId, original.Id);
        Assert.Equal(new Label("Receiving"), original.Value);
        Assert.Equal(initialTime, original.CreatedAt);
        Assert.Equal("desk", original.Author);
    }

    /// <summary>K5. Setting an `[Accumulates]` kind appends to `scope`'s floor in chronological order; `ReadAllAsync&lt;T&gt;()` and `GetAllAsync&lt;T&gt;()` return all active entries from root floor to leaf floor in order, while single-value `ReadAsync&lt;T&gt;()` and `ResolveAsync&lt;T&gt;()` on an `[Accumulates]` kind throw an error.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadAllAsync))]
    public async Task Accumulating_facts_are_read_in_floor_and_append_order()
    {
        // A museum, exhibit and visit keep separate notes, and the exhibit has one label.
        using var services = MuseumFixture.BuildServices();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var exhibit = museum.Then<Exhibit>("ceramics");
        var visit = exhibit.Then<Turn>("morning");
        var opened = new CatalogNote("Museum opened");
        var checkedCases = new CatalogNote("Display cases checked");
        var guideArrived = new CatalogNote("Guide arrived");
        var visitorArrived = new CatalogNote("Visitor arrived");
        await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);

        // The exhibit and visit write notes before the museum finishes its log.
        var checkedId = await exhibit.SetAsync(checkedCases, "registrar", Ct);
        var openedId = await museum.SetAsync(opened, "desk", Ct);
        var visitorId = await visit.SetAsync(visitorArrived, "desk", Ct);
        var guideId = await exhibit.SetAsync(guideArrived, "registrar", Ct);
        await museum.Then<Exhibit>("textiles").SetAsync(new CatalogNote("Textiles ready"), "desk", Ct);

        // A visitor reads the chain's notes as a list and the exhibit label individually.
        EntryId[] expected = [openedId, checkedId, guideId, visitorId];
        Assert.Equal(expected, (await visit.ReadAllAsync<CatalogNote>(Ct)).Select(entry => entry.Id));
        Assert.Equal(expected, (await visit.GetAllAsync<CatalogNote>(Ct)).Select(entry => entry.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => visit.ReadEntryAsync<CatalogNote>(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => visit.ReadAsync<CatalogNote>(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => visit.ResolveAsync<CatalogNote>(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => visit.ReadAllAsync<Label>(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => visit.GetAllAsync<Label>(Ct));
    }

    /// <summary>K6. `ReadAsync&lt;T&gt;()`, `ReadEntryAsync&lt;T&gt;()`, and `ReadAllAsync&lt;T&gt;()` return only facts already stored in the chain without invoking any fact provider.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadEntryAsync))]
    public async Task Passive_reads_return_only_stored_facts_in_the_chain()
    {
        // The sibling exhibit has its own label and catalog note.
        using var services = MuseumFixture.BuildServices();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var exhibit = museum.Then<Exhibit>("ceramics");
        var sibling = museum.Then<Exhibit>("textiles");
        await sibling.SetAsync(new Label("Woven panels"), "installer", Ct);
        await sibling.SetAsync(new CatalogNote("Panels inspected"), "registrar", Ct);

        // Look for the exhibit's facts before and after its museum records them.
        Assert.Null(await exhibit.ReadAsync<Label>(Ct));
        Assert.Null(await exhibit.ReadEntryAsync<Label>(Ct));
        Assert.Empty(await exhibit.ReadAllAsync<CatalogNote>(Ct));
        Assert.Null(await exhibit.ResolveAsync<Label>(Ct));
        Assert.Empty(await exhibit.GetAllAsync<CatalogNote>(Ct));
        var label = new Label("Museum collection");
        var id = await museum.SetAsync(label, "desk", Ct);
        var note = new CatalogNote("Museum opened");
        await museum.SetAsync(note, "desk", Ct);

        // The exhibit sees the saved museum facts.
        Assert.Equal(label, await exhibit.ReadAsync<Label>(Ct));
        Assert.Equal(label, await exhibit.ResolveAsync<Label>(Ct));
        Assert.Equal(id, (await exhibit.ReadEntryAsync<Label>(Ct))?.Id);
        Assert.Equal(note, Assert.Single(await exhibit.ReadAllAsync<CatalogNote>(Ct)).Value);
    }

    private static void RegisterAttributedLog(string name, Type attribute, Type parameter, object value)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run);
        var log = assembly.DefineDynamicModule("Catalog").DefineType(name, TypeAttributes.Public);
        log.SetCustomAttribute(new CustomAttributeBuilder(typeof(LivesOnAttribute<Exhibit>).GetConstructor([])!, []));
        log.SetCustomAttribute(new CustomAttributeBuilder(typeof(AccumulatesAttribute).GetConstructor([])!, []));
        log.SetCustomAttribute(new CustomAttributeBuilder(attribute.GetConstructor([parameter])!, [value]));

        var scan = typeof(FocusBatyrBuilder).GetMethod(nameof(FocusBatyrBuilder.FactsFromAssemblyOf))!
            .MakeGenericMethod(log.CreateType());
        MuseumFixture.ResolveStore(builder => scan.Invoke(builder, null));
    }
}
