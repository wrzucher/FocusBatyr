# FocusBatyr

FocusBatyr keeps the facts of one turn in memory. Specialists work at desks and write decisions with references to the versions they took. Your application chooses when to call each specialist and which versions to carry into the next turn. [Requirements](docs/requirements.md)

## Install

Use .NET 10.

```sh
dotnet add package FocusBatyr --prerelease
```

Register the assemblies that contain your fact descriptions. Open a fresh dependency injection scope for each turn, even for the same client.

```csharp
services.AddFocusBatyr(typeof(Turn).Assembly);

// At the start of a turn
using var session = provider.CreateScope();
var root = session.ServiceProvider.GetRequiredService<Scope>();
var turn = root.Open(new Company("shop")).Open(new Client("buyer")).Open(new Turn("first"));
```

## Floors

A scope is an opened floor, such as a company, client, or turn. Implement `IFloor` for a top-level floor and `IFloor<TParent>` for its children. `Scope.Open` takes the value's type and key to form an address. Reads see the current floor and its ancestors. Write a client ID or profile as an ordinary fact when a specialist needs it.

## Describe facts

Put attributes on the type of a fact's value or on a `FactKey<T>` field. Use a key to name a fact explicitly or to distinguish facts that share a value type.

- `[LivesOn<TFloor>]` selects the home floor. The default is the writing desk's floor.
- `[Accumulates]` keeps every decision on the floor. By default, the latest decision is current and earlier versions are available by ID.
- `[SeenBy(who…)]` selects the specialists who see a fact on an automatically assembled desk. Without a visibility setting, the fact appears on no automatic desk.
- `[Isolated]` prevents desks on or below that floor from writing above it.
- `[OneOf<TSource>]` on a string property limits it to a list from a fact visible on the writer's desk. Both `PutAsync` overloads check it, and `BasedOn` records the list version used.

Use `Scope.Declare` to describe a new fact or override settings for a scope, for example `turn.Declare(nameof(Answer), seenBy: ["consultant", "supervisor"])`. The nearest supplied setting wins.

Use `scope.Accumulates(typeof(Message))` or `scope.Accumulates(key)` to check whether decisions accumulate in this scope. The default is `false`.

A list can contain strings or items with one string property marked `[Key]`. Use `[OneOf<TSource>("CollectionName")]` to select a collection by name. Null string values pass the check.

## Prepare a turn

Before opening the first desk, import exact versions with `scope.Import(fact)` on their home floors. Use `Fact<T>.Restore` to rebuild a version from application data. An import preserves identity, time, author and direct references. Use immutable input values and distinct version IDs. Repeated imports of an ID must agree on metadata, direct references and the value under `EqualityComparer<T>.Default`. Use a nullable type such as `FactKey<decimal?>` for a numeric value that can be withdrawn.

For deferred inputs, bind a loader to a single key and floor. An explicit desk read can load it. Concurrent reads share the load. A missing result lasts for the turn. A failed load can be retried by another explicit request. A newer local decision wins over a late load.

```csharp
company.Import(Inventory, ct => warehouse.FindAsync(model, ct));
turn.Import(currencyVersion);
turn.Project("consultant", Offer, Currency, async (currency, view) =>
{
    if ((await view.ReadAsync(Inventory))?.Value is { } listing)
    {
        view.Show(new OfferText($"{listing.Model} for {currency}{listing.Price}"));
    }
});
```

## Work at a desk

Open a desk with `turn.Desk("consultant")` to use visibility settings, or pass an explicit list of keys. Each invocation gets its own desk ID and journal. `ISpecialist.DecideAsync(Desk)` may write zero or more facts.

```csharp
var desk = turn.Desk("consultant");
var offer = await desk.GetCardAsync(Offer);
if (offer is not null)
{
    var answer = await desk.PutAsync(new Answer(offer.Value.Text));
    // answer.BasedOn identifies the exact currency rule and listing.
}
```

- `PeekCardsAsync` previews available cards without taking inputs or requesting deferred data. `Take(card)` records the exact versions from that preview, even after the display changes. `GetCardAsync(key)` requests and takes one card. Use `OpenCardsAsync(key)` to request deferred inputs and choose individual rows with `Take`.
- A card carries its source facts and optional projection rule. Pass just its permitted presentation to a screen or model. Keep internal sources inside the trusted application.
- `GetAsync<T>()` takes one fact. `GetAllAsync()` takes every visible fact. A missing input is recorded by name with an empty ID. A written null has a real version ID. Missing inputs can be observed through `Scope.Missing`.
- `Taken` lists direct inputs. `Written` contains the desk's successful writes. Each write captures the inputs taken so far. Earlier decisions remain intact when more inputs arrive.
- `ChangesAsync(ct)` follows visible fact changes. Pass `Desk.Token` to specialist work. Only explicit cancellation stops a desk. Changing a fact never schedules or cancels work.

## Migration from 0.3

Use a scoped root and explicit imports instead of a global resolver or implicit store reads. Replace untyped values with `Fact<T>.Value`. Use `FactRef` for direct inputs. Inspect `Scope.FindAsync(id)` within the turn. `UnseenAsync` and `IsOutdatedAsync` are local diagnostics. The host controls retries.

Register an optional `IFactStore` to archive new versions before publication. For historical inspection call `FindManyAsync` once with the required references. Results are in request order, including duplicates and missing entries. A missing archive entry has no effect on the turn. Archive reads require application authorization. The application owns the call log, including what was actually displayed and which calls failed.

## Public API

Async entries show their awaited result types.

```text
Attributes
    [LivesOn<TFloor>]
    [Accumulates]
    [SeenBy(who...)]             SeenByAttribute.Everyone for all specialists
    [Isolated]
    [OneOf<TSource>(collection?)]

IFloor
    string Key
IFloor<TParent> : IFloor

ScopeAddress
    IReadOnlyList<FloorAddress> Floors
    ToString()

Scope
    Scope Open(floor)
    Import<T>(fact)
    Import<T>(key, load)
    Project<TRule, T>(who, card, rule, build)
    Desk Desk(who)
    Desk Desk(who, facts)
    Fact<T>? GetAsync<T>(key?)
    IReadOnlyList<Fact<T>> GetAllAsync<T>(key?)
    Fact? FindAsync(id)
    bool IsOutdatedAsync(fact)
    IReadOnlyList<Fact> UnseenAsync(fact)
    event Missing(desk, key)
    CancellationToken Token
    Cancel()
    Declare(name, livesOn?, many?, seenBy?)
    bool Accumulates(fact)

Desk
    Guid Id
    string Who
    IReadOnlyList<FactRef> Taken
    IReadOnlyList<Fact> Written
    IReadOnlyList<Card> PeekCardsAsync()
    IReadOnlyList<Card<T>> PeekCardsAsync<T>(key)
    IReadOnlyList<Card<T>> OpenCardsAsync<T>(key)
    Take(card)
    Card<T>? GetCardAsync<T>(key)
    Fact<T>? GetAsync<T>(key?)
    IReadOnlyList<Fact> GetAllAsync()
    IAsyncEnumerable<Fact> ChangesAsync(ct?)
    Fact<T> PutAsync<T>(value)
    Fact<T> PutAsync<T>(key, value)
    CancellationToken Token
    Cancel()

FactKey, FactKey<T>
    Name, Type

Fact, Fact<T>
    Id, Name, Ref, Author, CreatedAt, BasedOn
    Fact<T>.Value, Fact<T>.Restore(version, value, author, createdAt, basedOn)

Card, Card<T>
    Name, Projection, Sources
    Card<T>.Value

IProjection<T>
    Token, ReadAsync(key), ReadAllAsync(key), ReadManyAsync(key, selected), Show(value, sources)

ISpecialist
    DecideAsync(Desk desk)

IFactStore
    SaveAsync<T>(floor, fact, ct)
    IReadOnlyList<FactLookup> FindManyAsync(requested, ct)

FactLookup(Requested, Found)
FactRef(Id, Name)
FloorAddress(Name, Key)

FocusException
services.AddFocusBatyr(assemblies)
```

See the [generated API reference](docs/api/index.md).

## Dealership sample

Run the console sample from the checkout. It uses local inventory and needs no model key. Watch a consultant request an offer, then use a supervisor's remark in a second draft. [Sample source](samples/Dealership/Program.cs)

```sh
dotnet run --project samples/Dealership
```

## License

MIT
