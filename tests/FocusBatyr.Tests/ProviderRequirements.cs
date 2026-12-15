using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class ProviderRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>F7. `Key&lt;TFloor&gt;` supplies the string key of `TFloor` from the current chain (or `null` when requested as `Key&lt;TFloor&gt;?` and `TFloor` is not in the chain); requesting required `Key&lt;TFloor&gt;` when `TFloor` is not in the chain throws an error.</summary>
    [Fact]
    [Requirement<Key<Exhibit>>(nameof(Key<Exhibit>.Value))]
    public async Task A_floor_key_comes_from_the_chain_and_an_absent_key_requires_nullable()
    {
        // The exhibit has a visit and an archive on a separate branch.
        await using var services = ProviderMuseum.Build();
        var visit = ProviderMuseum.Open(services).Then<Turn>("morning");

        // The desk looks up the exhibit, then asks for the archive without a fallback.
        var keys = await visit.ResolveRequiredAsync<VisitKeys>(Ct);
        var missing = await Assert.ThrowsAsync<FocusException>(() => visit.ResolveAsync<ArchiveKey>(Ct));

        // The visit carries the exhibit key and cannot supply the archive key.
        Assert.Equal(new VisitKeys("local", "ceramics", null, true), keys);
        Assert.Contains(nameof(ArchiveRoom), missing.Message);
    }

    /// <summary>P1. A method marked `[Provides]` or `[Provides&lt;TView&gt;]` computes the kind of its return type (`T`, `T?`, `Task&lt;T&gt;`, `Task&lt;T?&gt;`, `ValueTask&lt;T&gt;`, `ValueTask&lt;T?&gt;`); two providers for the same kind fail at registration, naming both.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf))]
    public async Task Provider_return_shapes_supply_kinds_and_duplicate_providers_are_rejected()
    {
        // The exhibit desk supplies several kinds using synchronous and asynchronous methods.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");

        // The visit asks for each return shape, and a second catalog declares two writers for the same label.
        var ticket = await exhibit.ResolveRequiredAsync<ExhibitTicket>(Ct);
        var closed = await exhibit.ResolveAsync<ClosedDisplay>(Ct);
        var report = await visit.ResolveRequiredAsync<DeskReport>(Ct);
        var optional = await exhibit.ResolveRequiredAsync<OptionalPlacard>(Ct);
        var digest = await visit.ResolveRequiredAsync<NoteDigest>(Ct);
        var revision = await exhibit.ResolveRequiredAsync<Revision>(Ct);
        var duplicate = Assert.Throws<FocusConfigurationException>(() =>
            ProviderMuseum.RegisterCatalog(typeof(Label), [], "FirstLabelDesk", "SecondLabelDesk"));

        var mixedDuplicate = Assert.Throws<FocusConfigurationException>(() => ProviderMuseum.RegisterMethods(
            nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf), typeof(Label), [],
            ("RawLabelDesk", typeof(ProvidesAttribute)), ("ViewLabelDesk", typeof(ProvidesAttribute<VisitorView>))));

        var collection = new ServiceCollection();
        collection.AddSingleton<DeskLog>();
        collection.AddScoped<MuseumDesk>();
        collection.AddFocusBatyr(builder => builder.FloorsFromAssemblyOf<Museum>()
            .FactsFromAssemblyOf<Label>()
            .Provide<VisitorView, Turn, DeskStamp>(WriteStampAsync));
        using var duplicateServices = collection.BuildServiceProvider();
        var fluentDuplicate = Assert.Throws<FocusConfigurationException>(() => duplicateServices.GetRequiredService<ScopeStore>());

        // Each desk result has its declared kind and both duplicate writers are identified.
        Assert.NotNull(await exhibit.ResolveAsync<RoomSummary>(Ct));
        Assert.Null(await exhibit.ResolveAsync<ClosedTour>(Ct));
        Assert.NotNull(await visit.ResolveAsync<TourSummary>(Ct));
        Assert.NotNull(await exhibit.ResolveAsync<OptionalTour>(Ct));
        Assert.NotNull(await exhibit.ResolveAsync<GuidedTour>(Ct));
        Assert.NotNull(await exhibit.ResolveAsync<ViewRevision>(Ct));
        Assert.Contains("RawLabelDesk", mixedDuplicate.Message);
        Assert.Contains("ViewLabelDesk", mixedDuplicate.Message);
        Assert.NotEqual(Guid.Empty, ticket.Number);
        Assert.Null(closed);
        Assert.NotEqual(Guid.Empty, report.Desk);
        Assert.Equal("Uncatalogued", optional.Value);
        Assert.Empty(digest.Value);
        Assert.Equal(1, revision.Number);
        Assert.Contains("FirstLabelDesk", duplicate.Message);
        Assert.Contains("SecondLabelDesk", duplicate.Message);
        Assert.Contains($"{nameof(MuseumDesk)}.{nameof(MuseumDesk.Stamp)}", fluentDuplicate.Message);
        Assert.Contains($"{nameof(ProviderRequirements)}.{nameof(WriteStampAsync)}", fluentDuplicate.Message);
    }

    /// <summary>P2. Providers are resolved from DI within the current operation's service scope; the author recorded on a computed entry is the provider class's type name.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveRequiredEntryAsync))]
    public async Task Nested_providers_share_one_operation_scope_and_record_the_provider_class_as_author()
    {
        // The museum tracks desk instances and also has a site that keeps one desk for all visits.
        var log = new DeskLog();
        var sharedLog = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        await using var sharedServices = ProviderMuseum.Build(sharedLog, singletonDesk: true);
        var visit = ProviderMuseum.Open(services).Then<Turn>("morning");
        var sharedVisit = ProviderMuseum.Open(sharedServices).Then<Turn>("morning");

        // The report asks the same desk for a stamp, then a separate operation requests a spare report.
        var report = await visit.ResolveRequiredEntryAsync<DeskReport>(Ct);
        var spare = await visit.ResolveRequiredAsync<SpareReport>(Ct);
        var sharedReport = await sharedVisit.ResolveRequiredAsync<DeskReport>(Ct);
        var sharedSpare = await sharedVisit.ResolveRequiredAsync<SpareReport>(Ct);

        // The report and stamp share a desk, while a new operation opens and disposes its own desk.
        Assert.Equal(report.Value.Desk, report.Value.Stamp);
        Assert.Equal(nameof(MuseumDesk), report.Author);
        Assert.NotEqual(report.Value.Desk, spare.Desk);
        Assert.Equal(new[] { report.Value.Desk, spare.Desk }, log.Disposed);
        Assert.Equal(sharedReport.Desk, sharedSpare.Desk);
        Assert.Empty(sharedLog.Disposed);
    }

    /// <summary>P3. A required parameter (`T`) whose fact cannot be obtained stops the provider: the provider does not run, and its kind is not produced.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_missing_required_input_prevents_the_provider_from_running()
    {
        // The exhibit has no collection code.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);

        // The desk is asked to write a placard that requires the code.
        var placard = await exhibit.ResolveAsync<RequiredPlacard>(Ct);

        // No placard was written.
        Assert.Null(placard);
        Assert.Null(await exhibit.ReadEntryAsync<RequiredPlacard>(Ct));
        Assert.Equal(0, log.RequiredPlacards);
    }

    /// <summary>P4. An optional parameter (`T?`) whose fact is absent arrives as `null`, and the provider runs.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task An_absent_optional_input_arrives_as_null()
    {
        // The exhibit has no collection code.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);

        // The desk writes a placard that permits an absent code.
        var placard = await exhibit.ResolveAsync<OptionalPlacard>(Ct);

        // The desk printed its wording for an uncatalogued exhibit.
        Assert.Equal(new OptionalPlacard("Uncatalogued"), placard);
    }

    /// <summary>P5. An `IReadOnlyList&lt;T&gt;` parameter for an `[Accumulates]` kind receives all active entries in order (empty list when none exist).</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAllAsync))]
    public async Task An_accumulating_parameter_receives_visible_values_in_order_or_an_empty_list()
    {
        // Two visits start before the exhibit has catalog notes.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var museum = exhibit.At<Museum>();
        var empty = exhibit.Then<Turn>("empty");
        var visit = exhibit.Then<Turn>("morning");
        var emptyDigest = await empty.ResolveRequiredAsync<NoteDigest>(Ct);
        await visit.SetAsync(new CatalogNote("Visit"), "desk", Ct);
        await exhibit.SetAsync(new CatalogNote("Inspection"), "registrar", Ct);
        await museum.SetAsync(new CatalogNote("Opening"), "desk", Ct);
        await exhibit.SetAsync(new CatalogNote("Ready"), "registrar", Ct);

        // The desk summarizes the visit's stored notes.
        var digest = await visit.ResolveRequiredAsync<NoteDigest>(Ct);

        // The summary follows the chain's note order.
        Assert.Empty(emptyDigest.Value);
        Assert.Equal("Opening, Inspection, Ready, Visit", digest.Value);
    }

    /// <summary>P6. Inside the computation of kind `T`, reading `T` (as parameter `T?`, via `IFacts`, or through a projection) returns the previous version stored on its home floor (or `null` on first computation) without invoking `T`'s provider; declaring own kind `T` as a required non-nullable parameter fails at registration.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_provider_reads_its_previous_home_version_and_cannot_require_its_own_kind()
    {
        // A visit starts before the exhibit has a revision.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);
        var visit = exhibit.Then<Turn>("morning");
        await exhibit.At<Museum>().SetAsync(new Revision(90), "front desk", Ct);

        // The desk generates the first revision, then revises it after an expired visit override.
        var first = await visit.ResolveRequiredEntryAsync<Revision>(Ct);
        await visit.SetAsync(new Revision(100), "visit desk", TimeSpan.Zero, Ct);
        await exhibit.StaleAsync<Revision>("registrar", Ct);
        var second = await visit.ResolveRequiredEntryAsync<Revision>(Ct);
        var invalid = Assert.Throws<FocusConfigurationException>(() =>
            ProviderMuseum.RegisterCatalog(typeof(Revision), [typeof(Revision)], "RevisionDesk"));

        await exhibit.At<Museum>().SetAsync(new ViewRevision(90), "front desk", Ct);
        var projectedFirst = await visit.ResolveRequiredEntryAsync<ViewRevision>(Ct);
        await visit.SetAsync(new ViewRevision(100), "visit desk", TimeSpan.Zero, Ct);
        await exhibit.StaleAsync<ViewRevision>("registrar", Ct);
        var projectedSecond = await visit.ResolveRequiredEntryAsync<ViewRevision>(Ct);
        var invalidProjection = Assert.Throws<FocusConfigurationException>(() => ProviderMuseum.RegisterMethods(
            nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf), typeof(ViewRevision), [typeof(Text<ViewRevision>)],
            ("CuratorRevisionDesk", typeof(ProvidesAttribute<CuratorView>))));

        // Both desks counted from their own home history despite both other copies.
        Assert.Equal(1, projectedFirst.Value.Number);
        Assert.Empty(projectedFirst.InputIds);
        Assert.Equal(2, projectedSecond.Value.Number);
        Assert.Equal(projectedFirst.Id, Assert.Single(projectedSecond.InputIds));
        Assert.Contains("requires its own kind", invalidProjection.Message);
        Assert.Equal(1, first.Value.Number);
        Assert.Empty(first.InputIds);
        Assert.Equal(2, second.Value.Number);
        Assert.Equal(first.Id, Assert.Single(second.InputIds));
        Assert.Contains("requires its own kind", invalid.Message);
    }

    /// <summary>P7. Service parameters `CancellationToken`, `Key&lt;TFloor&gt;`, `Key&lt;TFloor&gt;?`, and `IFacts` (on `[Provides]`) or `IFacts&lt;TView&gt;` (on `[Provides&lt;TView&gt;]`) are supplied by the library; any unregistered parameter type fails at registration.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf))]
    public async Task Service_parameters_are_supplied_and_unregistered_parameters_are_rejected()
    {
        // The desk reports which cancellation token it receives.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var visit = ProviderMuseum.Open(services).Then<Turn>("morning");

        // The visit supplies its token and a separate catalog tries an undeclared input.
        await visit.ResolveRequiredAsync<VisitKeys>(Ct);
        var checks = await visit.ResolveRequiredAsync<EmptyDisplayChecks>(Ct);
        var invalid = Assert.Throws<FocusConfigurationException>(() =>
            ProviderMuseum.RegisterCatalog(typeof(Label), [typeof(Uri)], "AddressDesk"));

        await visit.SetAsync(new Label("Temporary label"), "visit desk", Ct);
        await visit.At<Exhibit>().SetAsync(new Label("Permanent label"), "registrar", Ct);
        var viewKeys = await visit.ResolveRequiredAsync<GalleryKeys>(Ct);
        var invalidView = Assert.Throws<FocusConfigurationException>(() => ProviderMuseum.RegisterMethods(
            nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf), typeof(GalleryKeys), [typeof(IFacts<VisitorView>)],
            ("WrongViewDesk", typeof(ProvidesAttribute<CuratorView>))));

        // Both desks received the token and the curator read its own gallery's label.
        Assert.Equal("ceramics/no archive: Title: Permanent label", viewKeys.Value);
        Assert.Contains(nameof(IFacts<VisitorView>), invalidView.Message);
        Assert.Contains("WrongViewDesk", invalidView.Message);
        Assert.Equal(Ct, log.Token);
        Assert.True(checks.BothAbsent);
        Assert.Contains(typeof(Uri).FullName!, invalid.Message);
        Assert.Contains("AddressDesk", invalid.Message);
    }

    /// <summary>P8. A provider returning `null` writes no fact and is not invoked again on that floor within the same operation.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_null_provider_result_is_reused_only_within_the_current_operation()
    {
        // One exhibit desk counts its checks of a closed display.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);

        // One computation asks twice, followed by a separate display lookup.
        var checks = await exhibit.ResolveRequiredAsync<EmptyDisplayChecks>(Ct);
        Assert.Equal(1, log.ClosedDisplays);
        var next = await exhibit.ResolveAsync<ClosedDisplay>(Ct);

        // Both checks saw absence, and a new operation can check the display again.
        Assert.True(checks.BothAbsent);
        Assert.Null(next);
        Assert.Null(await exhibit.ReadEntryAsync<ClosedDisplay>(Ct));
        Assert.Equal(2, log.ClosedDisplays);
    }

    /// <summary>P9. A computed fact is written to its kind's declared home floor (`[LivesOn&lt;TFloor&gt;]`): a `Case` fact is computed once and reused by subsequent turns, while a `Turn` fact lives only on that turn.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task Computations_are_written_to_the_home_floor_and_reused_there()
    {
        // Each visit posts its own label beside the exhibit's permanent label.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);
        var first = exhibit.Then<Turn>("morning");
        var second = exhibit.Then<Turn>("afternoon");
        var exhibitLabel = await exhibit.SetAsync(new Label("Glazed vessels"), "installer", Ct);
        await first.SetAsync(new Label("Morning tour"), "visit desk", Ct);
        await second.SetAsync(new Label("Afternoon tour"), "visit desk", Ct);

        // The morning visit issues its own ticket before both visits ask for the exhibit ticket.
        Assert.Null(await first.ReadAsync<ExhibitTicket>(Ct));
        Assert.Null(await first.ReadEntryAsync<ExhibitTicket>(Ct));
        Assert.Empty(await first.ReadAllAsync<CatalogNote>(Ct));
        var firstVisitTicket = await first.ResolveRequiredEntryAsync<VisitTicket>(Ct);
        var exhibitTicket = await first.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        var sharedTicket = await second.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        Assert.Null(await second.ReadEntryAsync<VisitTicket>(Ct));
        var secondVisitTicket = await second.ResolveRequiredEntryAsync<VisitTicket>(Ct);

        // Both visits share the ticket written from the exhibit's own label.
        Assert.Equal(1, log.ExhibitTickets);
        Assert.Equal(exhibitTicket.Id, sharedTicket.Id);
        Assert.Equal(exhibitTicket.Id, (await exhibit.ReadEntryAsync<ExhibitTicket>(Ct))?.Id);
        Assert.Equal("Glazed vessels", exhibitTicket.Value.Label);
        Assert.Equal("Glazed vessels", exhibitTicket.Value.StoredLabel);
        Assert.Equal(exhibitLabel, Assert.Single(exhibitTicket.InputIds));
        Assert.Null(exhibitTicket.Value.VisitKey);
        Assert.Null(exhibitTicket.Value.Visit);
        Assert.Null(await exhibit.ReadEntryAsync<VisitTicket>(Ct));
        Assert.NotEqual(firstVisitTicket.Id, secondVisitTicket.Id);
    }

    /// <summary>P10. An active fact set on a floor below the kind's home floor overrides the provider (the provider does not run); a fact set above the home floor does not prevent the provider from computing on its home floor (and serves as fallback if the provider does not produce a value).</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_lower_override_wins_and_a_higher_entry_is_a_fallback()
    {
        // The museum sets default tickets and the visit posts its own exhibit ticket.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);
        var museum = exhibit.At<Museum>();
        var visit = exhibit.Then<Turn>("morning");
        var local = await visit.SetAsync(new ExhibitTicket(Guid.NewGuid()), "visit desk", Ct);
        var higher = await museum.SetAsync(new ExhibitTicket(Guid.NewGuid()), "front desk", Ct);
        var fallback = await museum.SetAsync(new ClosedDisplay(), "front desk", Ct);

        // The visit, exhibit and closed display each look up their own ticket.
        Assert.Equal(local, (await visit.ResolveRequiredEntryAsync<ExhibitTicket>(Ct)).Id);
        Assert.Equal(0, log.ExhibitTickets);
        var computed = await exhibit.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);
        var closed = await visit.ResolveRequiredEntryAsync<ClosedDisplay>(Ct);

        // The exhibit computes under the higher default, while a null result leaves the higher fallback visible.
        Assert.NotEqual(higher, computed.Id);
        Assert.Equal(1, log.ExhibitTickets);
        Assert.Equal(1, log.ClosedDisplays);
        Assert.Equal(fallback, closed.Id);
    }

    /// <summary>P11. When a kind's home floor is not in the chain, its provider does not run; the kind is only read from floors present in the chain.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_provider_does_not_run_when_its_home_floor_is_absent()
    {
        // The archive is outside the ticket provider's exhibit chain.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var museum = ProviderMuseum.Open(services).At<Museum>();
        var archive = museum.Then<ArchiveRoom>("reserve");

        // The archive asks for a ticket without an exhibit and then reads the museum's default.
        var missing = await archive.ResolveAsync<ExhibitTicket>(Ct);
        var fallback = await museum.SetAsync(new ExhibitTicket(Guid.NewGuid()), "front desk", Ct);
        var present = await archive.ResolveRequiredEntryAsync<ExhibitTicket>(Ct);

        // The archive only uses the stored ticket in its chain.
        Assert.Null(missing);
        Assert.Equal(fallback, present.Id);
        Assert.Equal(0, log.ExhibitTickets);
    }

    /// <summary>P12. Providers forming a dependency cycle fail with `FocusCycleException` naming the cycle instead of hanging.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task A_cycle_through_a_parameter_and_dynamic_read_names_the_whole_cycle()
    {
        // Two routing desks ask for one another's directions.
        await using var services = ProviderMuseum.Build();
        var exhibit = ProviderMuseum.Open(services);

        // The exhibit asks for the first route.
        var error = await Assert.ThrowsAsync<FocusCycleException>(() => exhibit.ResolveAsync<LoopA>(Ct));

        // The route expresses the complete loop.
        Assert.Contains("LoopA -> LoopB -> LoopA", error.Message);
    }

    /// <summary>P13. An exception thrown by a provider or projection is wrapped in `FocusException` naming the service and fact kind, preserving the inner exception.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveAsync))]
    public async Task Provider_and_projection_failures_name_the_service_and_kind_and_preserve_the_error()
    {
        // The museum desk has a malformed display catalog.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);

        // The exhibit checks the catalog through its provider.
        var error = await Assert.ThrowsAsync<FocusException>(() => exhibit.ResolveAsync<BrokenDisplay>(Ct));

        await exhibit.SetAsync(new BrokenDisplay(), "registrar", Ct);
        var projectionError = await Assert.ThrowsAsync<FocusException>(() =>
            exhibit.As<CuratorView>().ReadAsync<Text<BrokenDisplay>>(Ct));

        var viewError = await Assert.ThrowsAsync<FocusException>(() => exhibit.ResolveAsync<BrokenTour>(Ct));

        // All failures identify the service and kind and carry the catalog failure.
        Assert.Contains(nameof(ViewDesk), viewError.Message);
        Assert.Contains(nameof(BrokenTour), viewError.Message);
        Assert.Same(log.Failure, viewError.InnerException);
        Assert.Contains(nameof(MuseumProjections), projectionError.Message);
        Assert.Contains(nameof(BrokenDisplay), projectionError.Message);
        Assert.Same(log.Failure, projectionError.InnerException);
        Assert.Contains(nameof(MuseumDesk), error.Message);
        Assert.Contains(nameof(BrokenDisplay), error.Message);
        Assert.Same(log.Failure, error.InnerException);
    }

    /// <summary>P14. `ResolveAsync&lt;T&gt;()` computes the fact and its missing or stale dependencies on demand and returns `null` when unavailable; `ResolveRequiredAsync&lt;T&gt;()` and `ResolveRequiredEntryAsync&lt;T&gt;()` throw `FocusMissingFactException` with the `Explain` trace of why the fact could not be produced.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ResolveRequiredAsync))]
    public async Task Computing_reads_resolve_missing_and_stale_inputs_and_explain_unavailability()
    {
        // The desk starts without a collection code.
        var clock = new MuseumClock(DateTimeOffset.UnixEpoch);
        await using var services = ProviderMuseum.Build(clock: clock);
        var exhibit = ProviderMuseum.Open(services);
        var morning = exhibit.Then<Turn>("morning");

        // The desk tries a card without the code, and then prints cards as the attendance count expires.
        Assert.Null(await morning.ResolveAsync<VisitorCard>(Ct));
        var missingValue = await Assert.ThrowsAsync<FocusMissingFactException>(() => morning.ResolveRequiredAsync<VisitorCard>(Ct));
        var missingEntry = await Assert.ThrowsAsync<FocusMissingFactException>(() => morning.ResolveRequiredEntryAsync<VisitorCard>(Ct));
        await exhibit.SetAsync(new CollectionCode("CER-42"), "registrar", Ct);
        var first = await morning.ResolveAsync<VisitorCard>(Ct);
        clock.Now += TimeSpan.FromSeconds(10);
        var next = await exhibit.Then<Turn>("afternoon").ResolveRequiredAsync<VisitorCard>(Ct);

        // Failures trace through both desks to the code, and later cards use a refreshed count.
        Assert.Equal(missingValue.Explain, missingEntry.Explain);
        Assert.Contains(nameof(MuseumDesk.PrintCard), missingValue.Explain);
        Assert.Contains(nameof(MuseumDesk.WriteRequired), missingValue.Explain);
        Assert.Contains(nameof(CollectionCode), missingValue.Explain);
        Assert.Equal(new VisitorCard("CER-42: 1"), first);
        Assert.Equal(new VisitorCard("CER-42: 2"), next);
    }

    /// <summary>P15. `.Provide&lt;TView, TFloor, TFact&gt;(provide)` registers `provide` as a provider of `TFact` for `TView` that follows the rules of `[Provides&lt;TView&gt;]`. It receives the operation's service scope, `IFacts&lt;TView&gt;`, `Key&lt;TFloor&gt;` and the `CancellationToken`, and records the delegate method's declaring type as author. A `TFloor` other than `TFact`'s home floor fails at registration.</summary>
    [Fact]
    [Requirement<FocusBatyrBuilder>(nameof(FocusBatyrBuilder.Provide))]
    public async Task A_delegate_provider_receives_the_operation_context_and_requires_its_home_floor()
    {
        // The placard writer shares a stamp desk with the catalog and reads its stamp through the visitor view.
        var collection = new ServiceCollection();
        collection.AddSingleton<DeskLog>();
        collection.AddScoped<MuseumDesk>();
        collection.AddFocusBatyr(builder => builder.FloorsFromAssemblyOf<Museum>()
            .FactsFromAssemblyOf<Label>()
            .Kind<StampedPlacard>(kind => kind.LivesOn<Turn>())
            .Project<VisitorView, DeskStamp, Text<DeskStamp>>(stamp => new($"Stamp {stamp.Desk}"))
            .Provide<VisitorView, Turn, StampedPlacard>(WritePlacardAsync));
        await using var services = collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var store = services.GetRequiredService<ScopeStore>();
        var visit = ProviderMuseum.Open(services).Then<Turn>("morning");

        // A visit requests a placard, while another catalog registers the writer on the exhibit floor.
        var placard = await visit.ResolveRequiredEntryAsync<StampedPlacard>(Ct);
        var stamp = await visit.ReadEntryAsync<DeskStamp>(Ct);
        var wrongFloor = Assert.Throws<FocusConfigurationException>(() => MuseumFixture.ResolveStore(builder => builder
            .Kind<StampedPlacard>(kind => kind.LivesOn<Turn>())
            .Provide<VisitorView, Exhibit, StampedPlacard>((_, _, _, _) => Task.FromResult<StampedPlacard?>(null))));

        // The visit keeps the placard with the desk's projected stamp and the writer's attribution.
        Assert.NotNull(stamp);
        Assert.Equal(new StampedPlacard("morning", $"Stamp {stamp.Value.Desk}", stamp.Value.Desk, Ct), placard.Value);
        Assert.Equal(placard.Id, (await visit.ReadEntryAsync<StampedPlacard>(Ct))?.Id);
        Assert.Equal(nameof(ProviderRequirements), placard.Author);
        var episode = Assert.Single(store.Episodes);
        Assert.Equal(typeof(VisitorView), episode.View);
        var input = Assert.Single(episode.Inputs);
        Assert.Equal(stamp.Id, input.Source);
        Assert.Equal(placard.Value.ShownStamp, input.Text);
        Assert.Contains(episode.Id.Value.ToString(), await store.ExplainAsync(placard.Id, Ct));
        Assert.Contains(nameof(StampedPlacard), wrongFloor.Message);
        Assert.Contains(nameof(Turn), wrongFloor.Message);
        Assert.Contains(nameof(Exhibit), wrongFloor.Message);
    }

    private static Task<DeskStamp?> WriteStampAsync(
        IServiceProvider services, IFacts<VisitorView> facts, Key<Turn> key, CancellationToken ct) =>
        Task.FromResult<DeskStamp?>(services.GetRequiredService<MuseumDesk>().Stamp());

    private static async Task<StampedPlacard?> WritePlacardAsync(
        IServiceProvider services, IFacts<VisitorView> facts, Key<Turn> key, CancellationToken ct)
    {
        var stamp = await facts.ResolveRequiredAsync<Text<DeskStamp>>(ct);
        return new(key.Value, stamp.Value, services.GetRequiredService<MuseumDesk>().Stamp().Desk, ct);
    }

    private sealed record StampedPlacard(string Visit, string ShownStamp, Guid Desk, CancellationToken Token);
}
