namespace FocusBatyr.Tests;

internal sealed class VisitorView : IView;
internal sealed class CuratorView : IView;
internal sealed class NoteView : IView;

[LivesOn<Museum>] internal sealed record Welcome(string Value);
[LivesOn<Exhibit>] internal sealed record Featured(string Value);
[LivesOn<Exhibit>] internal sealed record Admission(string Value);
[LivesOn<Exhibit>] internal sealed record RoomSummary(string Value);
[LivesOn<Turn>] internal sealed record TourSummary(string Value);
[LivesOn<Exhibit>] internal sealed record ViewRevision(int Number);
[LivesOn<Exhibit>] internal sealed record ClosedTour;
[LivesOn<Exhibit>] internal sealed record BrokenTour;
[LivesOn<Exhibit>] internal sealed record OptionalTour;
[LivesOn<Exhibit>] internal sealed record MissingTour;
[LivesOn<Exhibit>] internal sealed record GuidedTour;
internal sealed record GalleryTitle(string Value);
[LivesOn<Exhibit>] internal sealed record GalleryKeys(string Value);

internal sealed class MuseumProjections(DeskLog log)
{
    [Projects<VisitorView>(Order = 99), Projects<CuratorView>]
    public Text<Label> Title(Label label) => new($"Title: {label.Text}");

    [Projects<VisitorView>]
    public async Task<GalleryTitle> DisplayTitle(Label label, Key<Museum> museum, Key<Turn>? visit, CancellationToken ct)
    {
        log.Token = ct;
        await Task.Yield();
        return new($"{museum.Value}/{visit?.Value ?? "permanent"}: {label.Text}");
    }

    [Projects<VisitorView>(Order = 2)]
    public ValueTask<Text<Featured>> Feature(Featured fact) => ValueTask.FromResult(new Text<Featured>(fact.Value));

    [Projects<VisitorView>(Order = 1)]
    public Text<Welcome> Greet(Welcome fact) => new(fact.Value);

    [Projects<VisitorView>, Projects<NoteView>]
    public Text<CatalogNote> Note(CatalogNote note) => new(note.Text);

    [Projects<VisitorView>]
    public Text<Admission> Ticket(Admission ticket) => new(ticket.Value);

    [Projects<CuratorView>]
    public Text<ViewRevision> Revision(ViewRevision revision) => new(revision.Number.ToString());

    [Projects<CuratorView>]
    public Text<BrokenDisplay> Broken(BrokenDisplay display) => throw log.Failure;
}

internal sealed class ViewDesk(DeskLog log)
{
    [Provides]
    public Featured Feature(CollectionCode code) => new($"Feature: {code.Value}");

    [Provides<VisitorView>]
    public RoomSummary Describe(GalleryTitle? title, Text<Label>? heading,
        IReadOnlyList<Text<CatalogNote>> notes, IReadOnlyList<Text> rest) =>
        new($"{title?.Value}; {heading?.Value}; {string.Join(", ", notes.Select(note => note.Value))}; " +
            string.Join(", ", rest.Select(text => text.Value)));

    [Provides<NoteView>]
    public Task<TourSummary> Tour(IReadOnlyList<Text> rest) =>
        Task.FromResult(new TourSummary(string.Join(", ", rest.Select(text => text.Value))));

    [Provides<CuratorView>]
    public async ValueTask<ViewRevision?> Revise(Text<ViewRevision>? previous, IFacts<CuratorView> facts)
    {
        var passive = await facts.ReadAsync<Text<ViewRevision>>();
        var computing = await facts.ResolveAsync<Text<ViewRevision>>();
        if (previous?.Value != passive?.Value || previous?.Value != computing?.Value)
        {
            throw new InvalidOperationException("The curators received different revisions.");
        }

        return new(previous is null ? 1 : int.Parse(previous.Value) + 1);
    }

    [Provides<CuratorView>]
    public ClosedTour? Close() => null;

    [Provides<CuratorView>]
    public BrokenTour Broken() => throw log.Failure;

    [Provides<CuratorView>]
    public Task<OptionalTour?> Optional() => Task.FromResult<OptionalTour?>(new());

    [Provides<CuratorView>]
    public ValueTask<GuidedTour> Guide() => ValueTask.FromResult(new GuidedTour());

    [Provides<CuratorView>]
    public async Task<GalleryKeys> Keys(
        Key<Exhibit> exhibit, Key<ArchiveRoom>? archive, IFacts<CuratorView> facts, CancellationToken ct)
    {
        log.Token = ct;
        var title = await facts.ResolveRequiredAsync<Text<Label>>();
        return new($"{exhibit.Value}/{archive?.Value ?? "no archive"}: {title.Value}");
    }

    [Provides<VisitorView>]
    public MissingTour? Cancel(Text<Label> heading) => null;
}
