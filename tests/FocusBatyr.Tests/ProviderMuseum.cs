using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Extensions.DependencyInjection;

namespace FocusBatyr.Tests;

[LivesOn<Turn>] internal sealed record VisitKeys(string? Museum, string Exhibit, string? Archive, bool UnknownKeyIsAbsent);
[LivesOn<Turn>] internal sealed record ArchiveKey(string Value);
[LivesOn<Exhibit>] internal sealed record CollectionCode(string Value);
[LivesOn<Exhibit>] internal sealed record RequiredPlacard(string Value);
[LivesOn<Exhibit>] internal sealed record OptionalPlacard(string Value);
[LivesOn<Turn>] internal sealed record NoteDigest(string Value);
[LivesOn<Exhibit>] internal sealed record Revision(int Number);
[LivesOn<Turn>] internal sealed record DeskStamp(Guid Desk);
[LivesOn<Turn>] internal sealed record DeskReport(Guid Desk, Guid Stamp);
[LivesOn<Turn>] internal sealed record SpareReport(Guid Desk);
[LivesOn<Exhibit>, StaleBehavior(StaleBehavior.Cascade)] internal sealed record CountCaption(int Number);
[LivesOn<Exhibit>] internal sealed record ClosedDisplay;
[LivesOn<Exhibit>] internal sealed record EmptyDisplayChecks(bool BothAbsent);
[LivesOn<Turn>] internal sealed record VisitTicket(Guid Number);
[LivesOn<Exhibit>]
internal sealed record ExhibitTicket(
    Guid Number, string? Label = null, string? StoredLabel = null, string? VisitKey = null, VisitTicket? Visit = null);
[LivesOn<Exhibit>] internal sealed record LoopA;
[LivesOn<Exhibit>] internal sealed record LoopB;
[LivesOn<Exhibit>] internal sealed record BrokenDisplay;
[LivesOn<Turn>] internal sealed record VisitorCard(string Value);
[LivesOn<Exhibit>, StaleAfter(10)] internal sealed record TimedCount(int Number);
[LivesOn<Exhibit>, StaleAfter(10)] internal sealed record TimedCaption(string Value);
[LivesOn<Exhibit>, StaleBehavior(StaleBehavior.Cascade)] internal sealed record LiveCaption(string Value);
[LivesOn<Exhibit>] internal sealed record CachedCaption(string Value);
[LivesOn<Turn>, StaleBehavior(StaleBehavior.Cascade)] internal sealed record VisitorCaption(string Value);
[LivesOn<Exhibit>] internal sealed record LoanCode(string Value);
[LivesOn<Exhibit>] internal sealed record LoanPlacard(string Value);
[LivesOn<Turn>] internal sealed record LoanCard(string Value);
[LivesOn<Turn>] internal sealed record AuditCard(string Value);

internal sealed class DeskLog
{
    internal List<Guid> Disposed { get; } = [];
    internal int RequiredPlacards { get; set; }
    internal int ClosedDisplays { get; set; }
    internal int ExhibitTickets { get; set; }
    internal int TimedCounts { get; set; }
    internal bool HasLoanPlacard { get; set; } = true;
    internal CancellationToken Token { get; set; }
    internal Exception Failure { get; } = new FormatException("The display catalog has an invalid format.");
}

internal sealed class MuseumDesk(DeskLog log) : IAsyncDisposable
{
    private readonly Guid _desk = Guid.NewGuid();

    [Provides]
    public VisitKeys Locate(
        Key<Museum>? museum, Key<Exhibit> exhibit, Key<ArchiveRoom>? archive, Key<IFloor>? unknown, CancellationToken ct)
    {
        log.Token = ct;
        return new(museum?.Value, exhibit.Value, archive?.Value, unknown is null);
    }

    [Provides]
    public ArchiveKey LocateArchive(Key<ArchiveRoom> archive) => new(archive.Value);

    [Provides]
    public RequiredPlacard WriteRequired(CollectionCode code)
    {
        log.RequiredPlacards++;
        return new(code.Value);
    }

    [Provides]
    public Task<OptionalPlacard?> WriteOptional(CollectionCode? code) =>
        Task.FromResult<OptionalPlacard?>(new(code?.Value ?? "Uncatalogued"));

    [Provides]
    public ValueTask<NoteDigest> Summarize(IReadOnlyList<CatalogNote> notes) =>
        ValueTask.FromResult(new NoteDigest(string.Join(", ", notes.Select(note => note.Text))));

    [Provides]
    public async ValueTask<Revision?> Revise(Revision? previous, IFacts facts)
    {
        var read = await facts.ReadAsync<Revision>();
        var get = await facts.ResolveAsync<Revision>();
        if (previous != read || previous != get)
        {
            throw new InvalidOperationException("The desk received inconsistent revisions.");
        }

        return new((previous?.Number ?? 0) + 1);
    }

    [Provides]
    public Task<DeskReport> Report(DeskStamp stamp) => Task.FromResult(new DeskReport(_desk, stamp.Desk));

    [Provides]
    public DeskStamp Stamp() => new(_desk);

    [Provides]
    public SpareReport Spare() => new(_desk);

    [Provides]
    public ClosedDisplay? Close()
    {
        log.ClosedDisplays++;
        return null;
    }

    [Provides]
    public async Task<EmptyDisplayChecks> CheckClosed(ClosedDisplay? first, IFacts facts) =>
        new(first is null && await facts.ResolveAsync<ClosedDisplay>() is null);

    [Provides]
    public async Task<ExhibitTicket> IssueExhibitTicket(Label? label, IFacts facts, Key<Turn>? visit)
    {
        log.ExhibitTickets++;
        var storedLabel = await facts.ReadAsync<Label>();
        var visitTicket = await facts.ResolveAsync<VisitTicket>();
        return new(Guid.NewGuid(), label?.Text, storedLabel?.Text, visit?.Value, visitTicket);
    }

    [Provides]
    public VisitTicket IssueVisitTicket() => new(Guid.NewGuid());

    [Provides]
    public LoopA RouteA(LoopB other) => new();

    [Provides]
    public async Task<LoopB> RouteB(IFacts facts)
    {
        await facts.ResolveAsync<LoopA>();
        return new();
    }

    [Provides]
    public async Task<BrokenDisplay> CheckBroken()
    {
        await Task.Yield();
        throw log.Failure;
    }

    [Provides]
    public VisitorCard PrintCard(RequiredPlacard placard, TimedCount count) => new($"{placard.Value}: {count.Number}");

    [Provides]
    public TimedCount Count() => new(++log.TimedCounts);

    [Provides]
    public CountCaption CountBoard(TimedCount count) => new(count.Number);

    [Provides]
    public LiveCaption Caption(TimedCaption caption) => new(caption.Value);

    [Provides]
    public CachedCaption Cache(TimedCaption caption) => new(caption.Value);

    [Provides]
    public VisitorCaption ReadCaption(LiveCaption caption) => new(caption.Value);

    [Provides]
    public LoanPlacard? Loan(LoanCode code) => log.HasLoanPlacard ? new(code.Value) : null;

    [Provides]
    public async Task<LoanCard> RegisterLoan(IFacts facts) => new((await facts.ResolveRequiredAsync<LoanCode>()).Value);

    [Provides]
    public async Task<AuditCard> Audit(Label label, IReadOnlyList<CatalogNote> notes, IFacts facts)
    {
        var entry = await facts.ReadEntryAsync<CollectionCode>();
        var ticket = await facts.ResolveRequiredAsync<VisitTicket>();
        return new($"{label.Text}, {notes.Count}, {entry?.Value.Value}, {ticket.Number}");
    }

    public ValueTask DisposeAsync()
    {
        log.Disposed.Add(_desk);
        return ValueTask.CompletedTask;
    }
}

internal static class ProviderMuseum
{
    internal static ServiceProvider Build(
        DeskLog? log = null, TimeProvider? clock = null, bool singletonDesk = false, LocalLog? locals = null)
    {
        var services = new ServiceCollection();
        log ??= new DeskLog();
        services.AddSingleton(log);
        services.AddSingleton(locals ?? new LocalLog());
        if (clock is not null)
        {
            services.AddSingleton(clock);
        }

        if (singletonDesk)
        {
            services.AddSingleton<MuseumDesk>();
        }

        services.AddFocusBatyr(builder => ConfigureViews(builder.FloorsFromAssemblyOf<Museum>()
            .ProvidersFromAssemblyOf<MuseumDesk>().FactsFromAssemblyOf<Label>()));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    internal static Scope Open(ServiceProvider services) =>
        services.GetRequiredService<ScopeStore>().Open<Museum>("local").Then<Exhibit>("ceramics");

    private static void ConfigureViews(FocusBatyrBuilder builder) =>
        builder.ViewsFromAssemblyOf<VisitorView>().ProjectionsFromAssemblyOf<MuseumProjections>();

    internal static void RegisterCatalog(Type output, Type[] parameters, params string[] deskNames) =>
        RegisterMethods(nameof(FocusBatyrBuilder.ProvidersFromAssemblyOf), output, parameters,
            deskNames.Select(name => (name, typeof(ProvidesAttribute))).ToArray());

    internal static void RegisterMethods(string scanner, Type output, Type[] parameters,
        params (string Name, Type Attribute)[] methods)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("MuseumDesks"), AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("Catalog");
        Type? marker = null;
        foreach (var (name, attributeType) in methods)
        {
            var attribute = new CustomAttributeBuilder(attributeType.GetConstructor(Type.EmptyTypes)!, []);
            var desk = module.DefineType(name, TypeAttributes.Public | TypeAttributes.Class);
            var write = desk.DefineMethod("Write", MethodAttributes.Public, output, parameters);
            write.SetCustomAttribute(attribute);
            var il = write.GetILGenerator();
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Ret);
            marker = desk.CreateType();
        }

        var method = typeof(FocusBatyrBuilder).GetMethod(scanner)!
            .MakeGenericMethod(marker!);
        MuseumFixture.ResolveStore(builder =>
        {
            ConfigureViews(builder);
            method.Invoke(builder, null);
        });
    }
}
