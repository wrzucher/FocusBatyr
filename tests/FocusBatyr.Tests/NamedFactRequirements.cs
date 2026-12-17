using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class NamedFactRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>N1. A named fact has a nonblank, case-sensitive ordinal name. Within a store, the first write binds that name to its value type. Conflicting reads and writes fail without changing the stored value.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.SetAsync))]
    public async Task The_first_write_binds_the_ordinal_name_to_one_type_per_store()
    {
        // Two museums share a catalog service, and another catalog service is independent.
        using var services = BuildServices();
        using var separate = BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var other = store.Open<Museum>("sunstone").Then<Exhibit>("ceramics");
        var independent = separate.GetRequiredService<ScopeStore>().Open<Museum>("moonstone");
        var draft = new Fact<string>("Draft");
        var conflicting = new Fact<Label>("Draft");
        var lowerCase = new Fact<Label>("draft");
        var alternative = new Label("Glazed bowl");

        // The museums try distinct casing and a second type for the same name.
        Assert.Throws<ArgumentException>(() => new Fact<string>(" \t"));
        var id = await exhibit.SetAsync(draft, "Stoneware bowl", "cataloger", Ct);
        await other.SetAsync(lowerCase, alternative, "registrar", Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(() => other.SetAsync(conflicting, alternative, "registrar", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => exhibit.ReadAsync(conflicting, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => other.ReadEntryAsync(conflicting, Ct));
        await independent.SetAsync(conflicting, alternative, "registrar", Ct);

        // Each accepted catalog entry retains its name and value.
        Assert.Equal("Draft", draft.Name);
        Assert.Equal(id, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal("Stoneware bowl", await exhibit.ReadAsync(draft, Ct));
        Assert.Equal(alternative, await other.ReadAsync(lowerCase, Ct));
        Assert.Equal(alternative, await independent.ReadAsync(conflicting, Ct));
    }

    /// <summary>N2. ReadAsync and ReadEntryAsync return null for a missing named fact without binding its type or invoking a provider. An empty string is a present value.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadAsync))]
    public async Task Missing_named_reads_do_not_bind_the_type_or_compute_a_value()
    {
        // The museum desk can compute an exhibit count, and the exhibit has no caption yet.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var exhibit = ProviderMuseum.Open(services);
        var caption = new Fact<string>("Caption");
        var countCaption = new Fact<TimedCount>("Caption");

        // The installer checks for a caption before posting an intentionally blank one.
        Assert.Null(await exhibit.ReadAsync(countCaption, Ct));
        Assert.Null(await exhibit.ReadEntryAsync(countCaption, Ct));
        Assert.Null(await exhibit.ReadAsync(caption, Ct));
        Assert.Null(await exhibit.ReadEntryAsync(caption, Ct));
        var id = await exhibit.SetAsync(caption, "", "installer", Ct);

        // The blank caption is present and the desk has never been called.
        Assert.Equal("", await exhibit.ReadAsync(caption, Ct));
        var saved = await exhibit.ReadEntryAsync(caption, Ct);
        Assert.NotNull(saved);
        Assert.Equal(id, saved.Id);
        Assert.Empty(saved.Value);
        Assert.Equal(0, log.TimedCounts);
    }

    /// <summary>N3. Each named write to the current floor records the author and returns a new EntryId, even for identical text. It replaces only that name on that floor and leaves type-based facts unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.SetAsync))]
    public async Task Identical_draft_writes_create_distinct_versions_and_leave_other_facts_intact()
    {
        // The exhibit has a draft, and its display has a general label and caption.
        using var services = BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = store.Open<Museum>("moonstone").Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var draft = new Fact<string>("Draft");
        var caption = new Fact<string>("Caption");
        var labelId = await display.SetAsync("Gallery label", "curator", Ct);
        var captionId = await display.SetAsync(caption, "Stoneware", "installer", Ct);
        var inheritedId = await exhibit.SetAsync(draft, "Exhibit draft", "curator", Ct);

        // An editor posts the same draft twice to the display.
        var first = await display.SetAsync(draft, "Glazed stoneware bowl", "editor", Ct);
        var latest = await display.SetAsync(draft, "Glazed stoneware bowl", "editor", Ct);
        var saved = await display.ReadEntryAsync(draft, Ct);

        // The display sees the new authored draft and the other facts keep their versions.
        Assert.NotEqual(first, latest);
        Assert.Equal("editor", (await store.GetEntryAsync(draft, first, Ct)).Author);
        Assert.Equal(latest, saved?.Id);
        Assert.Equal("Glazed stoneware bowl", saved?.Value);
        Assert.Equal("editor", saved?.Author);
        Assert.Equal(inheritedId, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(captionId, (await display.ReadEntryAsync(caption, Ct))?.Id);
        Assert.Equal(labelId, (await display.ReadEntryAsync<string>(Ct))?.Id);
    }

    /// <summary>N4. A passive named read selects the nearest visible version. A child write is invisible to its parent, siblings and other roots.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.ReadEntryAsync))]
    public async Task A_display_reads_the_nearest_draft_and_does_not_share_its_override()
    {
        // Two displays share an exhibit, and another museum has a display with the same key.
        using var services = BuildServices();
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("moonstone");
        var exhibit = museum.Then<Exhibit>("ceramics");
        var display = exhibit.Then<Turn>("morning");
        var sibling = exhibit.Then<Turn>("afternoon");
        var other = store.Open<Museum>("sunstone").Then<Exhibit>("ceramics").Then<Turn>("morning");
        var draft = new Fact<string>("Draft");
        var museumId = await museum.SetAsync(draft, "Museum draft", "curator", Ct);

        // The exhibit and morning display each post a closer draft.
        Assert.Equal(museumId, (await display.ReadEntryAsync(draft, Ct))?.Id);
        var exhibitId = await exhibit.SetAsync(draft, "Exhibit draft", "registrar", Ct);
        Assert.Equal(exhibitId, (await display.ReadEntryAsync(draft, Ct))?.Id);
        var displayId = await display.SetAsync(draft, "Morning draft", "installer", Ct);

        // Each location sees only its own chain.
        Assert.Equal(displayId, (await display.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(exhibitId, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(exhibitId, (await sibling.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Null(await other.ReadEntryAsync(draft, Ct));
    }

    /// <summary>N5. GetEntryAsync with a named fact and its EntryId returns the original version and author without invoking a provider or changing the current version. A different name, a different value type or a type-only lookup cannot retrieve that named version.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.GetEntryAsync))]
    public async Task Exact_history_lookup_preserves_the_original_author_and_checks_the_named_kind()
    {
        // The museum desk can compute a count while two authors have posted count drafts.
        var log = new DeskLog();
        await using var services = ProviderMuseum.Build(log);
        var store = services.GetRequiredService<ScopeStore>();
        var exhibit = ProviderMuseum.Open(services);
        var draft = new Fact<TimedCount>("Draft");
        var originalId = await exhibit.SetAsync(draft, new TimedCount(12), "cataloger", Ct);
        var latest = await exhibit.SetAsync(draft, new TimedCount(13), "editor", Ct);

        // The curator looks up the older draft using its archived version ID.
        var original = await store.GetEntryAsync(draft, originalId, Ct);
        await Assert.ThrowsAsync<InvalidCastException>(() => store.GetEntryAsync(new Fact<TimedCount>("Caption"), originalId, Ct));
        await Assert.ThrowsAsync<InvalidCastException>(() => store.GetEntryAsync(new Fact<string>("Draft"), originalId, Ct));
        await Assert.ThrowsAsync<InvalidCastException>(() => store.GetEntryAsync<TimedCount>(originalId, Ct));

        // The original is preserved and the museum desk stays idle.
        Assert.Equal(originalId, original.Id);
        Assert.Equal(new TimedCount(12), original.Value);
        Assert.Equal("cataloger", original.Author);
        Assert.Equal(latest, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(0, log.TimedCounts);
    }

    /// <summary>N6. WithAuthor binds an author to a separate handle for the same scope. Then, NextAsync and At preserve that author for named writes. Other handles and provider attribution remain unchanged.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.WithAuthor))]
    public async Task The_author_follows_their_handle_through_the_floor_chain()
    {
        // An editor and a reviewer have their own handles for the same exhibit.
        await using var services = ProviderMuseum.Build();
        var store = services.GetRequiredService<ScopeStore>();
        var museum = store.Open<Museum>("moonstone");
        var exhibit = museum.Then<Exhibit>("ceramics");
        var draft = new Fact<string>("Draft");
        var editor = exhibit.WithAuthor("editor");
        var reviewer = exhibit.WithAuthor("reviewer");

        // They post to the exhibit, and the editor also posts to two displays and the museum.
        var edit = await editor.SetAsync(draft, "Exhibit draft", Ct);
        var review = await reviewer.SetAsync(draft, "Reviewed draft", Ct);
        var explicitWrite = await exhibit.SetAsync(draft, "Approved draft", "curator", Ct);
        var guided = editor.Then<Turn>("guided");
        var display = await guided.SetAsync(draft, "Guided display draft", Ct);
        var next = await editor.NextAsync<Turn>(Ct);
        var nextDisplay = await next.SetAsync(draft, "Next display draft", Ct);
        var parent = await guided.At<Museum>().SetAsync(draft, "Museum draft", Ct);
        var computed = await exhibit.ResolveRequiredEntryAsync<TimedCount>(Ct);

        // Every entry is visible in the intended location with its own author.
        Assert.Equal("editor", (await store.GetEntryAsync(draft, edit, Ct)).Author);
        Assert.Equal("reviewer", (await store.GetEntryAsync(draft, review, Ct)).Author);
        Assert.Equal("curator", (await store.GetEntryAsync(draft, explicitWrite, Ct)).Author);
        Assert.Equal(explicitWrite, (await exhibit.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(display, (await exhibit.Then<Turn>("guided").ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(nextDisplay, (await exhibit.Then<Turn>("turn-01").ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal(parent, (await museum.ReadEntryAsync(draft, Ct))?.Id);
        Assert.Equal("editor", (await store.GetEntryAsync(draft, display, Ct)).Author);
        Assert.Equal("editor", (await store.GetEntryAsync(draft, nextDisplay, Ct)).Author);
        Assert.Equal("editor", (await store.GetEntryAsync(draft, parent, Ct)).Author);
        Assert.Equal(nameof(MuseumDesk), computed.Author);
    }

    private static ServiceProvider BuildServices() =>
        MuseumFixture.BuildServices(builder => builder.Kind<string>(kind => kind.LivesOn<Exhibit>()));
}
