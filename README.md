# FocusBatyr

FocusBatyr 0.3 remembers facts, who wrote them, what each author saw, and whether an input has changed since. Your application chooses and runs the specialists and supplies its own database integration. [Requirements](docs/requirements.md)

## Install

Use .NET 10.

```sh
dotnet add package FocusBatyr --prerelease
```

Register Focus with `services.AddFocusBatyr(typeof(Turn).Assembly)` and resolve the root `Scope` from dependency injection. Pass the assemblies that contain your fact descriptions.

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

## Work at a desk

Open a desk with `turn.Desk("consultant")` to use the visibility settings, or pass an explicit list of fact types and keys. Use `GetAsync<T>()` to take one fact or `GetAllAsync()` to take the desk's visible facts. `PutAsync(value)` records the specialist as the author and keeps the direct inputs in `Fact.BasedOn`, including empty slots for absent inputs. Writing a null value records a decision. `Scope.FindAsync(id)` retrieves earlier versions. Inputs returned in `BasedOn` have an empty input list of their own.

Each `Scope.Desk` call gives the desk a stable `Desk.Id` you can log with model calls. Facts do not store the desk ID.

Automatic desks order facts by ordinal name, and explicit desks use the supplied order. Accumulating facts keep their write order within each floor. `BasedOn` preserves the order of a bulk read.

`Desk.ChangesAsync(ct)` lets a screen display untaken cards in desk order and follow writes within the process. A write wakes screens on its home floor and below. Pass a separate desk to the specialist writing a decision. A null-valued card removes a previously known card. Scope cancellation closes the stream, caller cancellation throws, and desk cancellation leaves the stream running.

The application or FlowBatyr runs `ISpecialist.DecideAsync(Desk)`, and the specialist can record any number of decisions using `Desk.Token` for cancellation.

## Staleness and cancellation

`Scope.UnseenAsync(fact)` returns changes by other authors to the decision's direct inputs, including unseen accumulated items. A returned fact with a null value records a withdrawal. `Scope.IsOutdatedAsync(fact)` and desk cancellation use the same check. FlowBatyr refreshes inputs and walks the chain one step at a time.

Pass `Desk.Token` to the specialist's work. A changed input can cancel the desk, and a canceled desk rejects writes. `Desk.Cancel()` cancels that desk. `Scope.Cancel()` cancels the scope and everything below it.

## Missing facts

When `Desk.GetAsync` asks for an allowed fact that is absent, Focus awaits the optional `IFactResolver` registered in DI and reads again. If the fact is still absent, `Scope.Missing` reports the desk and key on the requesting scope and its ancestors. Bulk desk reads and direct scope reads leave resolution to the caller.

## Store

The default store keeps facts in memory. Register an append-only `IFactStore` to save them across runs or share facts across processes. Focus queries the store by address and fact name on each read, and the store handles value serialization. `ScopeAddress` uses short floor type names and keys, such as `Company:showroom/Client:buyer`. Use unique short names for the floor types in the registered assemblies.

Opening a scope is synchronous. Holding a scope or one of its desks keeps its live settings and cancellation state available. Cancellation affects living scopes and desks in the same process.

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
    Floors
    ToString()

Scope
    Scope Open(floor)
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
    Id, Name, Value, Author, CreatedAt, BasedOn

ISpecialist
    DecideAsync(Desk desk)

IFactResolver
    ResolveAsync(scope, key, ct)

IFactStore
    SaveAsync(ScopeAddress floor, fact, ct)
    StoredFact? LatestAsync(ScopeAddress floor, name, ct)
    IReadOnlyList<StoredFact> AllAsync(ScopeAddress floor, name, ct)
    StoredFact? FindAsync(id, ct)

StoredFact
    Id, Name, Value, Author, CreatedAt, BasedOn

FocusException
services.AddFocusBatyr(assemblies)
```

See the [generated API reference](docs/api/index.md).

## Dealership sample

Run the console sample from the checkout. It uses local inventory and needs no model key. Watch a supervisor's remark make an answer outdated, then see a later turn request a catalog. [Sample source](samples/Dealership/Program.cs)

```sh
dotnet run --project samples/Dealership
```

## License

MIT
