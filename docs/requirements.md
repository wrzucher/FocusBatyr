# Requirements (0.2)

What the library guarantees. Each requirement is one test: the test's `<summary>` is the ID and the text below, word for word, and `[Requirement<T>(nameof(T.Member))]` links it to the public member it is about. Adding or changing a requirement requires the owner's approval.

> The released `0.1.0-preview.1` follows this file as of tag `v0.1.0-preview.1`.

Words used below:

- **floor** — a level of the scope hierarchy: a root type implementing `IFloor` or a child type implementing `IFloor<TParent>`;
- **chain** — the opened floors from the root floor down to the current floor (`Scope`);
- **fact** — an immutable value of a declared **kind** (its CLR type);
- **provider** — a method marked `[Provides]` or `[Provides<TView>]` on a DI-registered service, or a function registered with `.Provide<TView, TFloor, TFact>()`, that computes one kind of fact;
- **view** — a marker type implementing `IView` whose access and formatting of facts are defined by projections;
- **projection** — a method marked `[Projects<TView>]` on a DI-registered service (or `.AllowAsIs<TView, TFact>()`) translating one existing `TFact` for `TView`;
- **operation** — one top-level read or compute call on `Scope` or `IFacts<TView>` (`ResolveAsync`, `ResolveRequiredAsync`, `ResolveRequiredEntryAsync`, `GetAllAsync`, `ResolveTextsAsync`, `ReadAsync`, `ReadEntryAsync`, `ReadAllAsync`, `ReadTextsAsync`), owning one DI service scope and cycle/null-result tracking across nested calls.
- **local area** — the private single-value entries of one provider call. The call creates it before filling parameters. After the call returns, ordinary reads no longer search it; its entries stay reachable by `EntryId`.
- **registration** — ends at the first resolution of `ScopeStore`, when the final service collection is used to build and validate the configuration.

## F. Floors and chains

- **F1.** Floor nesting is declared in types (`IFloor` for a root, `IFloor<TParent>` for a nested floor); an unregistered parent floor or a cycle in floor types fails at registration.
- **F2.** Opening a floor with the same type and key (`Open<TFloor>(key)` / `Then<TFloor>(key)`) under the same parent accesses the same floor: a fact written through one scope handle is read through the other.
- **F3.** `NextAsync<TFloor>()` opens the next sequential key under that parent (`turn-01`, `turn-02`, and so on).
- **F4.** A fact written on a floor is visible from that floor and every floor below it, and never from its parent or a sibling floor.
- **F5.** When several floors of a chain hold active entries of the same single-value kind, the floor nearest to the reader wins.
- **F6.** `At<TFloor>()` returns the chain cut at `TFloor`; requesting a floor type not present in the chain throws an error.
- **F7.** `Key<TFloor>` supplies the string key of `TFloor` from the current chain (or `null` when requested as `Key<TFloor>?` and `TFloor` is not in the chain); requesting required `Key<TFloor>` when `TFloor` is not in the chain throws an error.

## K. Fact kinds and storage

- **K1.** Every non-local fact kind declares its home floor and options (`[LivesOn<TFloor>]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`) via attributes, fluent `Kind<T>(...)`, or both when identical; a non-local kind without a home floor or with conflicting declarations fails at registration.
- **K2.** Two fact kinds sharing the same simple type name across different namespaces fail at registration.
- **K3.** `scope.SetAsync` writes the fact directly to `scope`'s own floor, never mutating a parent floor.
- **K4.** Setting a single-value kind on a floor again appends a newer version on that floor; reads return the newest version, while older versions remain reachable by `EntryId`.
- **K5.** Setting an `[Accumulates]` kind appends to `scope`'s floor in chronological order; `ReadAllAsync<T>()` and `GetAllAsync<T>()` return all active entries from root floor to leaf floor in order, while single-value `ReadAsync<T>()` and `ResolveAsync<T>()` on an `[Accumulates]` kind throw an error.
- **K6.** `ReadAsync<T>()`, `ReadEntryAsync<T>()`, and `ReadAllAsync<T>()` return only facts already stored in the chain without invoking any fact provider.

## N. Named facts

- **N1.** A named fact has a nonblank, case-sensitive ordinal name. Within a store, the first write binds that name to its value type. Conflicting reads and writes fail without changing the stored value.
- **N2.** ReadAsync and ReadEntryAsync return null for a missing named fact without binding its type or invoking a provider. An empty string is a present value.
- **N3.** Each named write to the current floor records the author and returns a new EntryId, even for identical text. It replaces only that name on that floor and leaves type-based facts unchanged.
- **N4.** A passive named read selects the nearest visible version. A child write is invisible to its parent, siblings and other roots.
- **N5.** GetEntryAsync with a named fact and its EntryId returns the original version and author without invoking a provider or changing the current version. A different name, a different value type or a type-only lookup cannot retrieve that named version.
- **N6.** WithAuthor binds an author to a separate handle for the same scope. Then, NextAsync and At preserve that author for named writes. Other handles and provider attribution remain unchanged.
- **N7.** AcceptAsync activates only the named entry identified by the supplied EntryId on the receiving floor. It reuses the original entry with its ID, author, creation floor and history. Until acceptance, the child write leaves the receiving floor unchanged.
- **N8.** AcceptAsync can select a child version that has already been replaced. Later child writes leave the accepted version active on the receiving floor.
- **N9.** Sequential AcceptAsync calls for the same name make the last accepted entry active, even when acceptance reverses creation order.
- **N10.** After AcceptAsync, named reads still select the nearest active entry. A child keeps its own override, a sibling can inherit the accepted version, and each unaccepted child value stays visible only in its own chain.
- **N11.** A write on the receiving floor after AcceptAsync leaves the child's active entry and historical versions unchanged.
- **N12.** AcceptAsync throws InvalidCastException for a different name, a different value type or a type-only entry, and KeyNotFoundException for an unknown ID or an entry from another store. Failed acceptance leaves the receiving floor unchanged.
- **N13.** AcceptAsync throws InvalidOperationException when the entry was created on the receiving floor, under a different parent or on a deeper descendant, even if the direct child has accepted it. Failed acceptance leaves the receiving floor unchanged.
- **N14.** AcceptAsync throws InvalidOperationException for a default fact handle and OperationCanceledException for a canceled token, leaving the receiving floor unchanged.

## P. Providers

- **P1.** A method marked `[Provides]` or `[Provides<TView>]` computes the kind of its return type (`T`, `T?`, `Task<T>`, `Task<T?>`, `ValueTask<T>`, `ValueTask<T?>`); two providers for the same kind fail at registration, naming both.
- **P2.** Providers are resolved from DI within the current operation's service scope; the author recorded on a computed entry is the provider class's type name.
- **P3.** A required parameter (`T`) whose fact cannot be obtained stops the provider: the provider does not run, and its kind is not produced.
- **P4.** An optional parameter (`T?`) whose fact is absent arrives as `null`, and the provider runs.
- **P5.** An `IReadOnlyList<T>` parameter for an `[Accumulates]` kind receives all active entries in order (empty list when none exist).
- **P6.** Inside the computation of kind `T`, reading `T` (as parameter `T?`, via `IFacts`, or through a projection) returns the previous version stored on its home floor (or `null` on first computation) without invoking `T`'s provider; declaring own kind `T` as a required non-nullable parameter fails at registration.
- **P7.** Service parameters `CancellationToken`, `Key<TFloor>`, `Key<TFloor>?`, and `IFacts` (on `[Provides]`) or `IFacts<TView>` (on `[Provides<TView>]`) are supplied by the library; any unregistered parameter type fails at registration.
- **P8.** A provider returning `null` writes no fact and is not invoked again on that floor within the same operation.
- **P9.** A computed fact is written to its kind's declared home floor (`[LivesOn<TFloor>]`): a `Case` fact is computed once and reused by subsequent turns, while a `Turn` fact lives only on that turn.
- **P10.** An active fact set on a floor below the kind's home floor overrides the provider (the provider does not run); a fact set above the home floor does not prevent the provider from computing on its home floor (and serves as fallback if the provider does not produce a value).
- **P11.** When a kind's home floor is not in the chain, its provider does not run; the kind is only read from floors present in the chain.
- **P12.** Providers forming a dependency cycle fail with `FocusCycleException` naming the cycle instead of hanging.
- **P13.** An exception thrown by a provider or projection is wrapped in `FocusException` naming the service and fact kind, preserving the inner exception.
- **P14.** `ResolveAsync<T>()` computes the fact and its missing or stale dependencies on demand and returns `null` when unavailable; `ResolveRequiredAsync<T>()` and `ResolveRequiredEntryAsync<T>()` throw `FocusMissingFactException` with the `Explain` trace of why the fact could not be produced.
- **P15.** `.Provide<TView, TFloor, TFact>(provide)` registers `provide` as a provider of `TFact` for `TView` that follows the rules of `[Provides<TView>]`. It receives the operation's service scope, `IFacts<TView>`, `Key<TFloor>` and the `CancellationToken`, and records the delegate method's declaring type as author. A `TFloor` other than `TFact`'s home floor fails at registration.

## A. Staleness, confirmation, and retraction

- **A1.** A fact without staleness rules stays fresh until replaced, marked stale, or retracted.
- **A2.** A fact with `[StaleAfter]` (or `staleAfter` on `SetAsync`) becomes stale after that period measured by `TimeProvider`. `ReadAsync<T>()` and `ReadEntryAsync<T>()` still return the expired entry, marked stale; `ResolveAsync<T>()` recomputes it on the kind's home floor when the kind has a provider, and otherwise treats the expired entry as absent: it reads further up the chain or from the home floor's provider, and returns `null` when neither yields a value.
- **A3.** `scope.StaleAsync<T>(author)` and `scope.StaleAsync<T>(author, because)` mark the active entry on `scope`'s floor stale with author and optional cause `EntryId` (`ReadAsync<T>()` still returns its value, while the next `ResolveAsync<T>()` handles it as A2 handles an expired entry, on any floor); when `scope`'s floor has no active entry, `StaleAsync` is a no-op on `T`'s home floor and throws an error on any other floor.
- **A4.** When a kind is configured with `StaleBehavior.Cascade`, its entry is stale as soon as any input it was computed from is no longer the entry the chain serves (a newer version on any floor of the chain, an override on a lower floor, or a retraction). Before serving such a kind, `ResolveAsync<T>()` first refreshes its stale inputs (marked by `StaleAsync` or expired by `StaleAfter`) through `ResolveAsync`: an input whose refreshed entry keeps the same `EntryId` leaves the derived entry fresh, while an input recomputed into a new entry or withdrawn makes `ResolveAsync<T>()` recompute the derived entry. When configured with `StaleBehavior.NoAction` (the default), changes of its inputs leave the derived entry fresh.
- **A5.** `scope.ConfirmAsync<T>(author)` appends a confirmation with author and timestamp to the active entry on `scope`'s floor (restoring freshness if stale and resetting `StaleAfter` without running the provider); confirming when `scope`'s floor has no active entry throws an error.
- **A6.** `scope.RetractAsync<T>(author)` and `scope.RetractAsync<T>(author, because)` withdraw the active entry on `scope`'s floor (falling back to any entry on a higher floor) while preserving history by `EntryId`; when `scope`'s floor has no active entry, `RetractAsync` is a no-op on `T`'s home floor and throws an error on any other floor.
- **A7.** When recomputing a stale entry on its home floor produces `null` or lacks a required input, the stale entry is withdrawn on its home floor so neither `ResolveAsync` nor `ReadAsync` serves the invalidated value.

## V. Views, projections, and `Text`

- **V1.** `[Provides<TView>]` and `scope.As<TView>()` read every fact through `TView`'s projections; there are no global viewless projections — every projection names an explicit `TView` (a single method may carry multiple `[Projects<...>]` attributes to share logic across views). Raw `[Provides]` receives raw facts and fails at registration if it requests `Text` or `Text<TFact>`.
- **V2.** A method marked `[Projects<TView>(Order = 0)]` (or registered fluently with optional `Order`) translates one existing `TFact` parameter into a non-nullable `TShown` return type (`TShown`, `Task<TShown>`, or `ValueTask<TShown>`), optionally accepting `Key<TFloor>`, `Key<TFloor>?`, and `CancellationToken`; declaring zero or multiple fact parameters, `IFacts`, or a nullable return on `[Projects<TView>]` fails at registration. When `TFact` is absent, the projection is not called.
- **V3.** `.AllowAsIs<TView, TFact>()` permits `TView` to read `TFact` unchanged without a `[Projects<TView>]` method.
- **V4.** Requesting a parameter (`TFact`, `TShown`, or `Text<TFact>`) in `[Provides<TView>]` when `TView` has no matching projection fails at registration (and throws `FocusConfigurationException` when called on `As<TView>()`). Duplicate projections for `(TView, TFact, TShown)` or two projections producing the same custom `TShown` for `TView` fail at registration.
- **V5.** `Text<TFact>` derives from `Text`, exposing `string Value` and `Type FactType` equal to `typeof(TFact)`.
- **V6.** An `IReadOnlyList<Text>` parameter on `[Provides<TView>]` resolves (via `ResolveAsync`, invoking providers for missing or stale kinds) every kind that has a `Text<TFact>` projection for `TView` **except** kinds requested by other parameters of the same method, projects all resulting non-`null` facts, and omits absent ones.
- **V7.** `As<TView>().ResolveTextsAsync()` resolves (via `ResolveAsync`, invoking providers for missing or stale kinds) and projects all kinds with a `Text<TFact>` projection for `TView`; `As<TView>().ReadTextsAsync()` projects only facts already stored in the chain without invoking any fact provider.
- **V8.** For an `[Accumulates]` kind projected to `Text<TFact>`, `IReadOnlyList<Text<TFact>>` (and `IReadOnlyList<Text>` when not requested separately) yields one `Text<TFact>` per active entry in chronological order.
- **V9.** Elements in `IReadOnlyList<Text>` are ordered deterministically regardless of assembly reflection order: from root floor to leaf floor by each kind's home floor, then by the projection's `Order` (default `0`), then by `FactType.Name` (`StringComparer.Ordinal`).

## E. Episodes and explanation

- **E1.** Every `[Provides]` execution records the exact `EntryId`s of the facts it received or read.
- **E2.** Every `[Provides<TView>]` execution and every `As<TView>().Resolve*Async` or `As<TView>().GetAllAsync` call records an `Episode`: the view type, each projected input (both explicit parameters and every item in `IReadOnlyList<Text>`), its source `EntryId`, the projection used, and any `Text` value produced; a computed fact links to that `EpisodeId`. Passive `As<TView>().Read*Async` calls (`ReadAsync`, `ReadEntryAsync`, `ReadAllAsync`, `ReadTextsAsync`) are read-only and record no episode.
- **E3.** `ExplainAsync(entryId)` formats the causal tree down to external givens: providers, episodes and shown texts, staleness causes (`because`), confirmations, and retractions.
- **E4.** A raw `Entry<T>` produced through a view exposes that version's text projections in `ShownCards`. Each card preserves its original text, source `EntryId` and fact type in projection order. Reading the cards runs no providers or projections.
- **E5.** A view result with no text cards has an empty `ShownCards` list. Entries written directly, computed without a view or read through a projection have null `ShownCards`.

## D. Discovery from service registrations

- **D1.** The configuration is built and validated when `ScopeStore` is first resolved, from the final `IServiceCollection`; a service registered before or after `AddFocusBatyr` takes part, and declaration errors are thrown at that resolution.
- **D2.** A closed service registered in `IServiceCollection` whose implementation type declares `[Provides]`, `[Provides<TView>]`, or `[Projects<TView>]` methods takes part as a provider or projection without `ProvidersFromAssemblyOf` or `ProjectionsFromAssemblyOf`, including a closed generic type, and is resolved by its registered service type.
- **D3.** An implementation type found through several registrations, or through a registration and `…FromAssemblyOf`, takes part once.
- **D4.** Open generic and keyed registrations are ignored unless their implementation type declares `[Provides]`, `[Provides<TView>]`, or `[Projects<TView>]`, in which case building the configuration fails, naming the registration; building also fails, naming both registrations, when every registration of such an implementation is shadowed by a later registration of the same service type with a different implementation.
- **D5.** Every view named by `[Provides<TView>]`, `[Projects<TView>]`, `.AllowAsIs<TView, TFact>()`, `.Project<TView, TFact, TShown>()`, or `.Provide<TView, TFloor, TFact>()` is known without `ViewsFromAssemblyOf`.

## L. Call-local kinds

- **L1.** A `[Local]` kind has no home floor. Combining `[Local]` with `[LivesOn<TFloor>]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`, a fluent home floor or a floor-bound `Provide` fails at registration. Setting, confirming, retracting or marking a local kind stale on a floor fails.
- **L2.** Each provider call has a local area before parameter binding. Typed parameters and `IFacts` look there first, then in the calling local chain up to the first floor provider. A newly computed local result belongs to the requesting call.
- **L3.** After a call returns, its private entries remain reachable by `EntryId` and in `ExplainAsync`. Ordinary reads and sibling calls cannot see them. Resolving a local kind directly from a scope returns it for that operation only.
- **L4.** A floor provider sees its own local results and reads floor facts from its home. It cannot inherit the caller's local results.
- **L5.** `StaleBehavior.Cascade` follows local inputs to the first floor entries. Repeated resolutions reuse the result until a floor input changes, then recompute it once. `InputIds` still refer to the original direct inputs.
- **L6.** A cycle of local providers throws `FocusCycleException` with the cycle. An intervening floor provider starts its own local chain.
- **L7.** A local provider reading its own kind receives no previous version. A null result suppresses repeat computation in the same requesting call only.
- **L8.** Open text lists place local projections after floor projections. The episode records the exact shown text and the local source entry. Passive reads after the call show only stored floor facts.
