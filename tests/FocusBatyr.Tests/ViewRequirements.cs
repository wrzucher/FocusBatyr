using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class ViewRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>V1. `[Provides&lt;TView&gt;]` and `scope.As&lt;TView&gt;()` read every fact through `TView`'s projections; there are no global viewless projections — every projection names an explicit `TView` (a single method may carry multiple `[Projects&lt;...&gt;]` attributes to share logic across views). Raw `[Provides]` receives raw facts and fails at registration if it requests `Text` or `Text&lt;TFact&gt;`.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.As))]
    public async Task Each_view_reads_its_own_projections_and_raw_providers_cannot_request_text()
    {
        // A label is shared by the visitor and curator, while only visitors have a gallery title.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        await exhibit.SetAsync(new Label("Glazed vessels"), "registrar", Ct);

        // Both visitors and curators read the label. The visitor desk requests the gallery title.
        var visitor = await exhibit.As<VisitorView>().ReadAsync<Text<Label>>(Ct);
        var curator = await exhibit.As<CuratorView>().ReadAsync<Text<Label>>(Ct);
        var summary = await exhibit.ResolveRequiredAsync<RoomSummary>(Ct);
        await Assert.ThrowsAsync<FocusConfigurationException>(() => exhibit.As<CuratorView>().ReadAsync<GalleryTitle>(Ct));

        // The shared label looks the same in both views, and the desk receives the visitor rendering.
        Assert.Equal("Title: Glazed vessels", visitor?.Value);
        Assert.Equal(visitor?.Value, curator?.Value);
        Assert.StartsWith("local/permanent: Glazed vessels; Title: Glazed vessels", summary.Value);
        foreach (var type in new[] { typeof(Text), typeof(Text<Label>) })
        {
            Assert.Throws<FocusConfigurationException>(() =>
                ProviderMuseum.RegisterCatalog(typeof(RoomSummary), [type], "RawTextDesk"));
        }
    }

    /// <summary>V2. A method marked `[Projects&lt;TView&gt;(Order = 0)]` (or registered fluently with optional `Order`) translates one existing `TFact` parameter into a non-nullable `TShown` return type (`TShown`, `Task&lt;TShown&gt;`, or `ValueTask&lt;TShown&gt;`), optionally accepting `Key&lt;TFloor&gt;`, `Key&lt;TFloor&gt;?`, and `CancellationToken`; declaring zero or multiple fact parameters, `IFacts`, or a nullable return on `[Projects&lt;TView&gt;]` fails at registration. When `TFact` is absent, the projection is not called.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.ProjectionsFromAssemblyOf))]
    public async Task Projection_methods_take_one_fact_and_can_use_keys_and_cancellation()
    {
        // The museum has a visit but has yet to hang its label.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var visit = ProviderMuseum.Open(services).Then<Turn>("morning");
        var view = visit.As<VisitorView>();

        // A missing label skips the projection. Hanging it allows the desk to render with the visit key.
        Assert.Null(await view.ReadAsync<GalleryTitle>(Ct));
        Assert.False(log.Token.CanBeCanceled);
        Assert.Null(await view.ResolveAsync<GalleryTitle>(Ct));
        var id = await visit.SetAsync(new Label("Glazed vessels"), "registrar", Ct);
        var title = await view.ReadEntryAsync<GalleryTitle>(Ct);

        // The projected entry keeps its source ID and the renderer receives both keys and the token.
        Assert.Equal(id, title?.Id);
        Assert.Equal("local/morning: Glazed vessels", title?.Value.Value);
        Assert.Equal(Ct, log.Token);
        foreach (var (output, inputs) in new (Type, Type[])[]
        {
            (typeof(string), []),
            (typeof(string), [typeof(Label), typeof(Featured)]),
            (typeof(string), [typeof(Label), typeof(IFacts)]),
            (typeof(int?), [typeof(Label)]),
            (typeof(int), [typeof(Label)]),
            (typeof(Task<int>), [typeof(Label)]),
            (typeof(ValueTask<int>), [typeof(Label)])
        })
        {
            Assert.Throws<FocusConfigurationException>(() => ProviderMuseum.RegisterMethods(
                nameof(FocusBatyrBuilder.ProjectionsFromAssemblyOf), output, inputs,
                ("InvalidRenderer", typeof(ProjectsAttribute<VisitorView>))));
        }

        // The fluent registration also requires a reference type.
        var project = typeof(FocusBatyrBuilder).GetMethod(nameof(FocusBatyrBuilder.Project))!;
        Assert.Throws<ArgumentException>(() => project.MakeGenericMethod(typeof(VisitorView), typeof(Label), typeof(int)));

        await using var fluentServices = MuseumFixture.BuildServices(builder => builder
            .ViewsFromAssemblyOf<VisitorView>().Project<VisitorView, Label, GalleryTitle>(label => new(label.Text), order: 3));
        var museum = fluentServices.GetRequiredService<ScopeStore>().Open<Museum>("local");
        await museum.SetAsync(new Label("Porcelain"), "registrar", Ct);
        Assert.Equal(new GalleryTitle("Porcelain"), await museum.As<VisitorView>().ResolveRequiredAsync<GalleryTitle>(Ct));
    }

    /// <summary>V3. `.AllowAsIs&lt;TView, TFact&gt;()` permits `TView` to read `TFact` unchanged without a `[Projects&lt;TView&gt;]` method.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.AllowAsIs))]
    public async Task Allow_as_is_shows_the_original_fact()
    {
        // Visitors are allowed to see the original label.
        await using var services = MuseumFixture.BuildServices(builder => builder
            .ViewsFromAssemblyOf<VisitorView>().AllowAsIs<VisitorView, Label>());
        var museum = services.GetRequiredService<ScopeStore>().Open<Museum>("local");
        var label = new Label("Glazed vessels");
        await museum.SetAsync(label, "registrar", Ct);

        // The visitor reads the label through the view.
        var shown = await museum.As<VisitorView>().ResolveRequiredAsync<Label>(Ct);

        // The visitor receives the label itself.
        Assert.Same(label, shown);
    }

    /// <summary>V4. Requesting a parameter (`TFact`, `TShown`, or `Text&lt;TFact&gt;`) in `[Provides&lt;TView&gt;]` when `TView` has no matching projection fails at registration (and throws `FocusConfigurationException` when called on `As&lt;TView&gt;()`). Duplicate projections for `(TView, TFact, TShown)` or two projections producing the same custom `TShown` for `TView` fail at registration.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.As))]
    public async Task A_view_requires_one_unambiguous_projection_for_each_requested_type()
    {
        // The visitor view exposes the text of labels and a custom gallery title.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);

        // Requests for hidden representations fail in both usage and registration.
        foreach (var type in new[] { typeof(Label), typeof(Uri), typeof(Text<CollectionCode>) })
        {
            Assert.Throws<FocusConfigurationException>(() => ProviderMuseum.RegisterMethods(
                nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf), typeof(RoomSummary), [type],
                ("HiddenInputDesk", typeof(ProvidesAttribute<VisitorView>))));
        }

        await Assert.ThrowsAsync<FocusConfigurationException>(() => exhibit.As<VisitorView>().ResolveAsync<Label>(Ct));
        await Assert.ThrowsAsync<FocusConfigurationException>(() => exhibit.As<VisitorView>().ReadAsync<Uri>(Ct));
        await Assert.ThrowsAsync<FocusConfigurationException>(() => exhibit.As<VisitorView>().ResolveAsync<Text<CollectionCode>>(Ct));

        // Two renderers cannot claim the same text or custom title, even from different facts.
        Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(builder => builder
            .ViewsFromAssemblyOf<VisitorView>().ProjectionsFromAssemblyOf<MuseumProjections>()
            .Project<VisitorView, Label, Text<Label>>(label => new(label.Text))));
        Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(builder => builder
            .ViewsFromAssemblyOf<VisitorView>().ProjectionsFromAssemblyOf<MuseumProjections>()
            .Project<VisitorView, Featured, GalleryTitle>(feature => new(feature.Value))));
    }

    /// <summary>V5. `Text&lt;TFact&gt;` derives from `Text`, exposing `string Value` and `Type FactType` equal to `typeof(TFact)`.</summary>
    [Fact]
    [Requirement<Text>(nameof(Text.FactType))]
    public void Text_exposes_the_value_and_source_fact_kind()
    {
        // The gallery prepares a text label.
        Text text = new Text<Label>("Glazed vessels");

        // The generic text identifies its source kind through the base type.
        Assert.Equal("Glazed vessels", text.Value);
        Assert.Equal(typeof(Label), text.FactType);
    }

    /// <summary>V6. An `IReadOnlyList&lt;Text&gt;` parameter on `[Provides&lt;TView&gt;]` resolves (via `ResolveAsync`, invoking providers for missing or stale kinds) every kind that has a `Text&lt;TFact&gt;` projection for `TView` except kinds requested by other parameters of the same method, projects all resulting non-`null` facts, and omits absent ones.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task Remaining_texts_compute_inputs_and_exclude_each_explicit_kind()
    {
        // The gallery has a title, a note, and a catalog code that can supply the feature.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        await visit.SetAsync(new Label("Visit label"), "visit desk", Ct);
        await exhibit.SetAsync(new Label("Permanent label"), "registrar", Ct);
        await exhibit.SetAsync(new CatalogNote("New case"), "registrar", Ct);
        await exhibit.SetAsync(new CollectionCode("CER-42"), "registrar", Ct);

        // The exhibit desk prints a summary from the exhibit's chain.
        var summary = await visit.ResolveRequiredAsync<RoomSummary>(Ct);

        // The label and notes appear only through explicit parameters, and the absent admission is omitted.
        Assert.Equal("local/permanent: Permanent label; Title: Permanent label; New case; Feature: CER-42", summary.Value);
        Assert.Equal(new Featured("Feature: CER-42"), await exhibit.ReadAsync<Featured>(Ct));
    }

    /// <summary>V7. `As&lt;TView&gt;().ResolveTextsAsync()` resolves (via `ResolveAsync`, invoking providers for missing or stale kinds) and projects all kinds with a `Text&lt;TFact&gt;` projection for `TView`; `As&lt;TView&gt;().ReadTextsAsync()` projects only facts already stored in the chain without invoking any fact provider.</summary>
    [Fact]
    [Requirement<IFacts<VisitorView>>(nameof(IFacts<VisitorView>.ResolveTextsAsync))]
    public async Task Passive_text_reads_skip_providers_and_computing_reads_refresh_sources()
    {
        // The gallery catalog has a feature code and a stale welcome poster.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var view = exhibit.As<VisitorView>();
        await exhibit.SetAsync(new CollectionCode("CER-42"), "registrar", Ct);
        await exhibit.SetAsync(new Welcome("Old welcome"), "registrar", TimeSpan.Zero, Ct);

        // The screen first reads its stored cards, then asks for current cards.
        var stored = await view.ReadTextsAsync(Ct);
        Assert.Null(await exhibit.ReadAsync<Featured>(Ct));
        var current = await view.ResolveTextsAsync(Ct);

        // Only the computing read obtains the missing feature and omits the expired poster.
        Assert.Equal("Old welcome", Assert.Single(stored).Value);
        Assert.Equal("Feature: CER-42", Assert.Single(current).Value);
        await exhibit.SetAsync(new CollectionCode("CER-43"), "registrar", Ct);
        await exhibit.StaleAsync<Featured>("registrar", Ct);
        Assert.Equal("Feature: CER-43", Assert.Single(await view.ResolveTextsAsync(Ct)).Value);
    }

    /// <summary>V8. For an `[Accumulates]` kind projected to `Text&lt;TFact&gt;`, `IReadOnlyList&lt;Text&lt;TFact&gt;&gt;` (and `IReadOnlyList&lt;Text&gt;` when not requested separately) yields one `Text&lt;TFact&gt;` per active entry in chronological order.</summary>
    [Fact]
    [Requirement<IFacts<VisitorView>>(nameof(IFacts<VisitorView>.ResolveTextsAsync))]
    public async Task Accumulating_texts_keep_floor_and_append_order_in_typed_and_open_lists()
    {
        // The museum, exhibit and visit each contribute notes.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        var first = await exhibit.At<Museum>().SetAsync(new CatalogNote("Loan"), "registrar", Ct);
        var second = await exhibit.SetAsync(new CatalogNote("Unpacked"), "registrar", Ct);
        var third = await exhibit.SetAsync(new CatalogNote("Installed"), "registrar", Ct);
        var fourth = await visit.SetAsync(new CatalogNote("Visited"), "visit desk", Ct);

        // The exhibit takes notes explicitly, and the tour asks for the open list.
        var room = await visit.ResolveRequiredAsync<RoomSummary>(Ct);
        var tour = await visit.ResolveRequiredAsync<TourSummary>(Ct);
        var notes = await visit.As<NoteView>().GetAllAsync<Text<CatalogNote>>(Ct);

        // Both lists keep every note in chain order, and entries retain the original IDs.
        Assert.Equal("; ; Loan, Unpacked, Installed; ", room.Value);
        Assert.Equal("Loan, Unpacked, Installed, Visited", tour.Value);
        Assert.Equal(new[] { first, second, third, fourth }, notes.Select(note => note.Id));
        Assert.Equal(new[] { "Loan", "Unpacked", "Installed", "Visited" }, notes.Select(note => note.Value.Value));
    }

    /// <summary>V9. Elements in `IReadOnlyList&lt;Text&gt;` are ordered deterministically regardless of assembly reflection order: from root floor to leaf floor by each kind's home floor, then by the projection's `Order` (default `0`), then by `FactType.Name` (`StringComparer.Ordinal`).</summary>
    [Fact]
    [Requirement<IFacts<VisitorView>>(nameof(IFacts<VisitorView>.ReadTextsAsync))]
    public async Task Open_text_lists_sort_by_home_floor_then_order_then_ordinal_fact_name()
    {
        // The visit overrides a museum fact and the exhibit has two equally ordered notes and admission cards.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        await exhibit.SetAsync(new Featured("Feature"), "registrar", Ct);
        await exhibit.SetAsync(new CatalogNote("Note"), "registrar", Ct);
        await exhibit.SetAsync(new Admission("Ticket"), "registrar", Ct);
        await exhibit.At<Museum>().SetAsync(new Welcome("Welcome"), "registrar", Ct);
        await visit.SetAsync(new Label("Visit label"), "visit desk", Ct);

        // The screen assembles the texts.
        var texts = await visit.As<VisitorView>().ReadTextsAsync(Ct);

        // The visit label sorts with its museum home floor, and admission precedes the equally ordered note.
        Assert.Equal(new[] { "Welcome", "Title: Visit label", "Ticket", "Note", "Feature" },
            texts.Select(text => text.Value));
    }

    /// <summary>E2. Every `[Provides&lt;TView&gt;]` execution and every `As&lt;TView&gt;().Resolve*Async` or `As&lt;TView&gt;().GetAllAsync` call records an `Episode`: the view type, each projected input (both explicit parameters and every item in `IReadOnlyList&lt;Text&gt;`), its source `EntryId`, the projection used, and any `Text` value produced; a computed fact links to that `EpisodeId`. Passive `As&lt;TView&gt;().Read*Async` calls (`ReadAsync`, `ReadEntryAsync`, `ReadAllAsync`, `ReadTextsAsync`) are read-only and record no episode.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.As))]
    public async Task Provider_and_computing_view_reads_record_exact_shown_inputs()
    {
        // The gallery has a label, an admission card and a note.
        await using var services = ProviderMuseum.Build();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        var label = await exhibit.SetAsync(new Label("Porcelain"), "registrar", Ct);
        var admission = await exhibit.SetAsync(new Admission("Free entry"), "registrar", Ct);
        var note = await exhibit.SetAsync(new CatalogNote("New shelf"), "registrar", Ct);
        var view = exhibit.As<VisitorView>();

        // The screen reads passively, then the desk prints a summary and the screen requests each computing read.
        await view.ReadAsync<GalleryTitle>(Ct);
        await view.ReadEntryAsync<Text<Label>>(Ct);
        await view.ReadAllAsync<Text<CatalogNote>>(Ct);
        await view.ReadTextsAsync(Ct);
        Assert.Empty(store.Episodes);
        var summary = await exhibit.ResolveRequiredEntryAsync<RoomSummary>(Ct);
        var desk = Assert.Single(store.Episodes);
        await view.ResolveAsync<GalleryTitle>(Ct);
        await view.ResolveRequiredAsync<Text<Label>>(Ct);
        await view.ResolveRequiredEntryAsync<Text<Admission>>(Ct);
        await view.GetAllAsync<Text<CatalogNote>>(Ct);
        await view.ResolveTextsAsync(Ct);

        // The desk episode links to the summary with every source and shown text, and each screen request has an episode.
        Assert.Equal(typeof(VisitorView), desk.View);
        Assert.Equal(new[] { label, label, note, admission }, desk.Inputs.Select(input => input.Source));
        Assert.Equal(new[] { null, "Title: Porcelain", "New shelf", "Free entry" },
            desk.Inputs.Select(input => input.Text));
        Assert.EndsWith(nameof(MuseumProjections.DisplayTitle), desk.Inputs[0].Projection.Name);
        Assert.Contains(desk.Id.Value.ToString(), await store.ExplainAsync(summary.Id, Ct));
        Assert.Equal(6, store.Episodes.Count);
        Assert.All(store.Episodes, episode => Assert.Equal(typeof(VisitorView), episode.View));
        Assert.Contains(store.Episodes, episode => episode.Id != desk.Id &&
            episode.Inputs.Select(input => input.Source).SequenceEqual(new[] { label, admission, note }));
    }

    /// <summary>E3. `ExplainAsync(entryId)` formats the causal tree down to external givens: providers, episodes and shown texts, staleness causes (`because`), confirmations, and retractions.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.ExplainAsync))]
    public async Task Explanations_follow_providers_episodes_and_entry_changes_to_given_facts()
    {
        // The gallery summary uses a label and a feature computed from a catalog code.
        await using var services = ProviderMuseum.Build();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        var label = await exhibit.SetAsync(new Label("Porcelain"), "installer", Ct);
        var code = await exhibit.SetAsync(new CollectionCode("CER-42"), "registrar", Ct);
        var summary = await exhibit.ResolveRequiredEntryAsync<RoomSummary>(Ct);
        await exhibit.StaleAsync<RoomSummary>("curator", code, Ct);
        await exhibit.ConfirmAsync<RoomSummary>("reviewer", Ct);
        await exhibit.RetractAsync<RoomSummary>("director", label, Ct);

        // The archivist retrieves the retired summary's trace and asks about a tour that could not run.
        var trace = await store.ExplainAsync(summary.Id, Ct);
        var missing = await Assert.ThrowsAsync<FocusMissingFactException>(() => exhibit.ResolveRequiredAsync<MissingTour>(Ct));

        // The archive shows the causal inputs, the words seen by the desk, and the later decisions.
        foreach (var fragment in new[]
        {
            nameof(ViewDesk.Describe), nameof(VisitorView), nameof(MuseumProjections.Title), "Title: Porcelain",
            "Feature: CER-42", nameof(ViewDesk.Feature), "by registrar", "by installer",
            $"because [{code.Value}]", "Confirm by reviewer", $"because [{label.Value}]", "Retract by director",
            "Stale by curator"
        })
        {
            Assert.Contains(fragment, trace);
        }

        Assert.Contains("returned null", missing.Explain);
        Assert.Contains("Title: Porcelain", missing.Explain);
        Assert.Contains(label.Value.ToString(), missing.Explain);
    }
}
