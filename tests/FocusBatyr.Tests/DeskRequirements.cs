using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeskRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>E4. A raw `Entry&lt;T&gt;` produced through a view exposes that version's `Desk`. Its read-only `Cards` preserve each text, source `EntryId` and fact type in projection order. Reading an old desk runs no providers or projections.</summary>
    [Fact]
    [Requirement<Entry<Notice>>(nameof(Entry<Notice>.Desk))]
    public async Task Equal_notices_keep_the_cards_of_their_own_version()
    {
        // The museum announces free admission before the ticket office confirms it.
        await using var services = Build();
        var store = services.GetRequiredService<ScopeStore>();
        var board = services.GetRequiredService<NoticeBoard>();
        var exhibit = ProviderMuseum.Open(services);
        var label = await exhibit.SetAsync(new Label("Porcelain"), "curator", Ct);
        var first = await exhibit.ResolveRequiredEntryAsync<Notice>(Ct);
        var ticket = await exhibit.SetAsync(new Admission("Free"), "ticket office", Ct);
        await exhibit.StaleAsync<Notice>("editor", Ct);
        var second = await exhibit.ResolveRequiredEntryAsync<Notice>(Ct);

        // Read the two versions in reverse order, after even the ticket price has changed.
        await exhibit.SetAsync(new Admission("Paid"), "ticket office", Ct);
        var calls = (board.Publications, board.Renderings, store.Episodes.Count);
        var newer = await store.GetEntryAsync<Notice>(second.Id, Ct);
        var older = await store.GetEntryAsync<Notice>(first.Id, Ct);

        // Only the later notice had support. A typed title adds no extra text card.
        Assert.Equal(older.Value, newer.Value);
        Assert.NotEqual(older.Id, newer.Id);
        var cards = Assert.IsType<Desk>(newer.Desk).Cards;
        Assert.Equal([label, ticket], cards.Select(card => card.Source));
        Assert.Equal([typeof(Label), typeof(Admission)], cards.Select(card => card.FactType));
        Assert.Equal(["Exhibit: Porcelain", "Admission: Free"], cards.Select(card => card.Text));
        Assert.Equal(label, Assert.Single(Assert.IsType<Desk>(older.Desk).Cards).Source);
        Assert.Same(first.Desk, older.Desk);
        Assert.Equal(calls, (board.Publications, board.Renderings, store.Episodes.Count));
    }

    /// <summary>E5. A view result with no text cards has an empty desk. Entries written directly, computed without a view or read through a projection have a null `Desk`.</summary>
    [Fact]
    [Requirement<Entry<Notice>>(nameof(Entry<Notice>.Desk))]
    public async Task Only_raw_view_results_expose_a_desk_even_if_empty()
    {
        // An editor starts with an empty board, then receives a private admission card.
        await using var services = Build();
        var exhibit = ProviderMuseum.Open(services);
        var empty = await exhibit.ResolveRequiredEntryAsync<Notice>(Ct);
        await exhibit.SetAsync(new Admission("Members only"), "ticket office", Ct);
        await exhibit.StaleAsync<Notice>("editor", Ct);
        var published = await exhibit.ResolveRequiredEntryAsync<Notice>(Ct);

        // Visitors see the public notice. An archivist also keeps a manually written version.
        var visitor = await exhibit.As<PublicBoard>().ReadEntryAsync<Text<Notice>>(Ct);
        var copy = await exhibit.ResolveRequiredEntryAsync<NoticeCopy>(Ct);
        await exhibit.SetAsync(new Notice("Closed"), "archivist", Ct);
        var manual = await exhibit.ReadEntryAsync<Notice>(Ct);

        Assert.Empty(Assert.IsType<Desk>(empty.Desk).Cards);
        Assert.Single(Assert.IsType<Desk>(published.Desk).Cards);
        Assert.NotNull(visitor);
        Assert.Equal(published.Id, visitor.Id);
        Assert.Null(visitor.Desk);
        Assert.Null(copy.Desk);
        Assert.NotNull(manual);
        Assert.Null(manual.Desk);
    }

    private static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddFocusBatyr(builder => builder.FloorsFromAssemblyOf<Museum>().FactsFromAssemblyOf<Notice>());
        services.AddSingleton<NoticeBoard>();
        return services.BuildServiceProvider();
    }
}

[LivesOn<Exhibit>] internal sealed record Notice(string Message);
[LivesOn<Exhibit>] internal sealed record NoticeCopy(string Message);
internal sealed class PublicBoard : IView;

internal sealed class NoticeBoard : IView
{
    internal int Publications { get; private set; }
    internal int Renderings { get; private set; }

    [Projects<NoticeBoard>]
    public GalleryTitle Title(Label label) => new(label.Text);

    [Projects<NoticeBoard>]
    public Text<Label> Heading(Label label)
    {
        Renderings++;
        return new($"Exhibit: {label.Text}");
    }

    [Projects<NoticeBoard>]
    public Text<Admission> Price(Admission admission)
    {
        Renderings++;
        return new($"Admission: {admission.Value}");
    }

    [Provides<NoticeBoard>]
    public Notice Publish(GalleryTitle? title, Text<Label>? heading, IReadOnlyList<Text> rest)
    {
        Publications++;
        return new("Free entry");
    }

    [Projects<PublicBoard>]
    public Text<Notice> PublicText(Notice notice) => new(notice.Message);

    [Provides]
    public NoticeCopy Archive(Notice notice) => new(notice.Message);
}
