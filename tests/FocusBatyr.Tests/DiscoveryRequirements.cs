using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DiscoveryRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>D1. The configuration is built and validated when `ScopeStore` is first resolved, from the final `IServiceCollection`; a service registered before or after `AddFocusBatyr` takes part, and declaration errors are thrown at that resolution.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Open))]
    public async Task First_store_resolution_discovers_services_registered_before_and_after_catalog_setup()
    {
        // The museum enrolls desks on either side of catalog setup.
        var collection = new ServiceCollection();
        collection.AddScoped(_ => new CatalogDesk<Label>(new("Glazed vessels")));
        AddCatalog(collection);
        collection.AddScoped(_ => new CatalogDesk<ConservationStatus>(new("Reviewed")));
        using var services = collection.BuildServiceProvider();

        // Another museum adds a desk for a kind it never declared.
        var invalid = new ServiceCollection();
        AddCatalog(invalid);
        invalid.AddScoped(_ => new CatalogDesk<string>("Unclassified"));
        using var invalidServices = invalid.BuildServiceProvider();
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("local");
        var error = Assert.Throws<FocusConfigurationException>(() => invalidServices.GetRequiredService<ScopeStore>());

        // Both desks supply their facts, and the undeclared kind surfaces at the first store request.
        Assert.Same(store, services.GetRequiredService<ScopeStore>());
        Assert.Equal(new Label("Glazed vessels"), await museum.ResolveRequiredAsync<Label>(Ct));
        Assert.Equal(new ConservationStatus("Reviewed"), await museum.Then<Exhibit>("ceramics").ResolveRequiredAsync<ConservationStatus>(Ct));
        Assert.Contains(typeof(CatalogDesk<string>).ToString(), error.Message);
    }

    /// <summary>D2. A closed service registered in `IServiceCollection` whose implementation type declares `[Provides]`, `[Provides&lt;TView&gt;]`, or `[Projects&lt;TView&gt;]` methods takes part as a provider or projection without `ProvidersFromAssemblyOf` or `ProjectionsFromAssemblyOf`, including a closed generic type, and is resolved by its registered service type.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task Closed_generic_desks_and_renderers_use_their_registered_service_type()
    {
        // Two desks and the title renderer register under their own service contracts.
        var collection = new ServiceCollection();
        collection.AddSingleton(new Label("Glazed vessels"));
        collection.AddSingleton(new ConservationStatus("Reviewed"));
        collection.AddScoped<ICatalogDesk<Label>, CatalogDesk<Label>>();
        collection.AddScoped<ICatalogDesk<ConservationStatus>, CatalogDesk<ConservationStatus>>();
        collection.AddSingleton<ICatalogRenderer>(new CatalogRenderer<Label>("Title"));
        AddCatalog(collection);
        using var services = collection.BuildServiceProvider();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");

        // The visitor requests the title, and the curator requests the conservation status.
        var title = await museum.As<RendererView>().ResolveRequiredAsync<Text<Label>>(Ct);
        var status = await museum.Then<Exhibit>("ceramics").ResolveRequiredAsync<ConservationStatus>(Ct);

        // Each desk supplies its own fact, and the renderer supplies its wording.
        Assert.Equal("Title: Glazed vessels", title.Value);
        Assert.Equal(new ConservationStatus("Reviewed"), status);
    }

    /// <summary>D3. An implementation type found through several registrations, or through a registration and `…FromAssemblyOf`, takes part once.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf))]
    public async Task Each_implementation_contributes_once_across_registrations_and_assembly_scans()
    {
        // The assembly roster and the service registry both list the desk and renderer.
        var collection = new ServiceCollection();
        var log = new DeskLog();
        collection.AddSingleton(log);
        collection.AddScoped<IAsyncDisposable, MuseumDesk>();
        collection.AddFocusBatyr(builder => builder.FloorsFromAssemblyOf<Museum>()
            .FactsFromAssemblyOf<Label>().ProvidersFromAssemblyOf<MuseumDesk>()
            .ProjectionsFromAssemblyOf<MuseumProjections>());
        collection.AddScoped<MuseumDesk>();
        collection.AddScoped<MuseumProjections>();
        collection.AddSingleton(new MuseumProjections(log));
        await using var services = collection.BuildServiceProvider();
        var exhibit = services.GetRequiredService<ScopeStore>().Open<Museum>("local").Then<Exhibit>("ceramics");
        await exhibit.SetAsync(new Label("Glazed vessels"), "registrar", Ct);

        // The exhibit requests a ticket and the visitor reads its label.
        var ticket = await exhibit.ResolveRequiredAsync<ExhibitTicket>(Ct);
        var title = await exhibit.As<VisitorView>().ReadAsync<Text<Label>>(Ct);

        // The desk wrote one ticket, and the visitor has one title for the label.
        Assert.Equal("Glazed vessels", ticket.Label);
        Assert.Equal(1, log.ExhibitTickets);
        Assert.Equal("Title: Glazed vessels", title?.Value);
    }

    /// <summary>D4. Open generic and keyed registrations are ignored unless their implementation type declares `[Provides]`, `[Provides&lt;TView&gt;]`, or `[Projects&lt;TView&gt;]`, in which case building the configuration fails, naming the registration; building also fails, naming both registrations, when every registration of such an implementation is shadowed by a later registration of the same service type with a different implementation.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Open))]
    public async Task Unsupported_attributed_registrations_and_shadowed_implementations_fail_at_store_resolution()
    {
        // The spare desks make no fact declarations.
        var collection = new ServiceCollection();
        collection.AddScoped(typeof(PlainDesk<>));
        collection.AddKeyedScoped<PlainDesk<Label>>("spare desk");
        AddCatalog(collection);
        using var services = collection.BuildServiceProvider();

        // Two other museums enroll unsupported desks that do declare facts.
        var openCollection = new ServiceCollection();
        openCollection.AddScoped(typeof(CatalogDesk<>));
        AddCatalog(openCollection);
        using var openServices = openCollection.BuildServiceProvider();
        var keyedCollection = new ServiceCollection();
        AddCatalog(keyedCollection);
        keyedCollection.AddKeyedScoped<ICatalogDesk<Label>, CatalogDesk<Label>>("label desk");
        using var keyedServices = keyedCollection.BuildServiceProvider();

        // One catalog replaces the label desk. Another also lists the original desk by its own type.
        var shadowedCollection = new ServiceCollection();
        RegisterCompetingDesks(shadowedCollection);
        using var shadowedServices = shadowedCollection.BuildServiceProvider();
        var selfRegisteredCollection = new ServiceCollection();
        selfRegisteredCollection.AddSingleton(new Label("Glazed vessels"));
        selfRegisteredCollection.AddScoped<CatalogDesk<Label>>();
        RegisterCompetingDesks(selfRegisteredCollection);
        using var selfRegisteredServices = selfRegisteredCollection.BuildServiceProvider();

        // Unsupported registrations are named. A desk with a usable registration can still supply its fact.
        Assert.NotNull(services.GetRequiredService<ScopeStore>());
        var open = Assert.Throws<FocusConfigurationException>(() => openServices.GetRequiredService<ScopeStore>());
        Assert.Contains(typeof(CatalogDesk<>).ToString(), open.Message);
        var keyed = Assert.Throws<FocusConfigurationException>(() => keyedServices.GetRequiredService<ScopeStore>());
        Assert.Contains(typeof(ICatalogDesk<Label>).ToString(), keyed.Message);
        Assert.Contains("label desk", keyed.Message);
        var shadowed = Assert.Throws<FocusConfigurationException>(() => shadowedServices.GetRequiredService<ScopeStore>());
        Assert.Contains(typeof(ICatalogDesk<Label>).ToString(), shadowed.Message);
        Assert.Contains(typeof(CatalogDesk<Label>).ToString(), shadowed.Message);
        Assert.Contains(typeof(PlainDesk<Label>).ToString(), shadowed.Message);
        var museum = selfRegisteredServices.GetRequiredService<ScopeStore>().Open<Museum>("local");
        Assert.Equal(new Label("Glazed vessels"), await museum.ResolveRequiredAsync<Label>(Ct));
    }

    /// <summary>D5. Every view named by `[Provides&lt;TView&gt;]`, `[Projects&lt;TView&gt;]`, `.AllowAsIs&lt;TView, TFact&gt;()`, `.Project&lt;TView, TFact, TShown&gt;()`, or `.Provide&lt;TView, TFloor, TFact&gt;()` is known without `ViewsFromAssemblyOf`.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.As))]
    public async Task Each_provider_projection_or_fluent_declaration_makes_its_view_known()
    {
        // The museum introduces five views, each named in one declaration.
        var collection = new ServiceCollection();
        collection.AddScoped<VisitorDesk<Label>>();
        collection.AddSingleton(new CatalogRenderer<Label>("Title"));
        collection.AddFocusBatyr(builder => builder.FloorsFromAssemblyOf<Museum>().FactsFromAssemblyOf<Label>()
            .AllowAsIs<OriginalView, Label>()
            .Project<CardView, Label, GalleryTitle>(label => new(label.Text))
            .Provide<AdmissionView, Exhibit, Admission>((_, _, _, _) => Task.FromResult<Admission?>(null)));
        using var services = collection.BuildServiceProvider();
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var label = new Label("Glazed vessels");
        await museum.SetAsync(label, "registrar", Ct);

        // The desk prints its summary and each reader opens its view.
        var summary = await museum.Then<Exhibit>("ceramics").ResolveRequiredAsync<RoomSummary>(Ct);
        var desk = await museum.As<DeskView>().ReadTextsAsync(Ct);
        var rendered = await museum.As<RendererView>().ReadAsync<Text<Label>>(Ct);
        var original = await museum.As<OriginalView>().ReadAsync<Label>(Ct);
        var card = await museum.As<CardView>().ReadAsync<GalleryTitle>(Ct);
        var admission = await museum.As<AdmissionView>().ReadTextsAsync(Ct);

        // The provider views are empty, and the other views show their declared representations.
        Assert.Equal(new RoomSummary("Welcome"), summary);
        Assert.Empty(desk);
        Assert.Equal("Title: Glazed vessels", rendered?.Value);
        Assert.Same(label, original);
        Assert.Equal(new GalleryTitle(label.Text), card);
        Assert.Empty(admission);
    }

    private static void AddCatalog(IServiceCollection collection) =>
        collection.AddFocusBatyr(builder => builder.FloorsFromAssemblyOf<Museum>().FactsFromAssemblyOf<Label>());

    private static void RegisterCompetingDesks(IServiceCollection collection)
    {
        collection.AddScoped<ICatalogDesk<Label>, CatalogDesk<Label>>();
        AddCatalog(collection);
        collection.AddScoped<ICatalogDesk<Label>, PlainDesk<Label>>();
    }

    private interface ICatalogDesk<TFact>;
    private interface ICatalogRenderer;

    private sealed class CatalogDesk<TFact>(TFact fact) : ICatalogDesk<TFact> where TFact : class
    {
        [Provides]
        public TFact ReadCard() => fact;
    }

    private sealed class CatalogRenderer<TCatalog>(string prefix) : ICatalogRenderer
    {
        [Projects<RendererView>]
        public Text<Label> Render(Label label) => new($"{prefix}: {label.Text}");
    }

    private sealed class VisitorDesk<TCatalog>
    {
        public VisitorDesk() { }

        [Provides<DeskView>]
        public RoomSummary Welcome() => new("Welcome");
    }

    private sealed class PlainDesk<TFact> : ICatalogDesk<TFact>;
    private sealed class DeskView : IView;
    private sealed class RendererView : IView;
    private sealed class OriginalView : IView;
    private sealed class CardView : IView;
    private sealed class AdmissionView : IView;
}
