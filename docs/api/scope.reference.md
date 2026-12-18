# Scope reference

[Library API](index.md) · [Overview](scope.md)

## Operations

<a id="type-focusbatyr-scope"></a>

### Scope

[Source](../../src/FocusBatyr/Scope.cs)

A handle to the chain of floors ending at the current floor.

<a id="type-focusbatyr-scope-then"></a>

#### Then&lt;TFloor&gt;

Opens a direct child floor, reusing it when the type and key match.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | string |

**Returns:** Scope

**Requirements**

- F2. Opening a floor with the same type and key (`Open<TFloor>(key)` / `Then<TFloor>(key)`) under the same parent accesses the same floor: a fact written through one scope handle is read through the other. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)

<a id="type-focusbatyr-scope-nextasync"></a>

#### NextAsync&lt;TFloor&gt;

Opens the next sequential child floor of the specified type.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Scope&gt;

**Requirements**

- F3. `NextAsync<TFloor>()` opens the next sequential key under that parent (`turn-01`, `turn-02`, and so on). — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)

<a id="type-focusbatyr-scope-at"></a>

#### At&lt;TFloor&gt;

Returns the chain ending at the specified floor type.

[Source](../../src/FocusBatyr/Scope.cs)

**Returns:** Scope

**Requirements**

- F6. `At<TFloor>()` returns the chain cut at `TFloor`; requesting a floor type not present in the chain throws an error. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)

<a id="type-focusbatyr-scope-setasync-d2c24b85"></a>

#### SetAsync&lt;T&gt;

Appends a fact to the current floor and returns the new version's ID.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| value | T |
| author | string |
| ct | CancellationToken |

**Returns:** Task&lt;[EntryId](shared.md#type-focusbatyr-entryid)&gt;

**Requirements**

- K3. `scope.SetAsync` writes the fact directly to `scope`'s own floor, never mutating a parent floor. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- K4. Setting a single-value kind on a floor again appends a newer version on that floor; reads return the newest version, while older versions remain reachable by `EntryId`. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- N1. A named fact has a nonblank, case-sensitive ordinal name. Within a store, the first write binds that name to its value type. Conflicting reads and writes fail without changing the stored value. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)
- N3. Each named write to the current floor records the author and returns a new EntryId, even for identical text. It replaces only that name on that floor and leaves type-based facts unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scope-setasync-78c2ebf9"></a>

#### SetAsync&lt;T&gt;

Appends a single-value fact with a per-entry staleness period.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| value | T |
| author | string |
| staleAfter | TimeSpan |
| ct | CancellationToken |

**Returns:** Task&lt;[EntryId](shared.md#type-focusbatyr-entryid)&gt;

**Requirements**

- K3. `scope.SetAsync` writes the fact directly to `scope`'s own floor, never mutating a parent floor. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- K4. Setting a single-value kind on a floor again appends a newer version on that floor; reads return the newest version, while older versions remain reachable by `EntryId`. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- N1. A named fact has a nonblank, case-sensitive ordinal name. Within a store, the first write binds that name to its value type. Conflicting reads and writes fail without changing the stored value. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)
- N3. Each named write to the current floor records the author and returns a new EntryId, even for identical text. It replaces only that name on that floor and leaves type-based facts unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scope-setasync-66edd7fe"></a>

#### SetAsync&lt;T&gt;

Writes a named fact to the current floor and returns its new version's ID.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | [Fact](shared.md#type-focusbatyr-fact-1)&lt;T&gt; |
| value | T |
| author | string |
| ct | CancellationToken |

**Returns:** Task&lt;[EntryId](shared.md#type-focusbatyr-entryid)&gt;

**Requirements**

- K3. `scope.SetAsync` writes the fact directly to `scope`'s own floor, never mutating a parent floor. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- K4. Setting a single-value kind on a floor again appends a newer version on that floor; reads return the newest version, while older versions remain reachable by `EntryId`. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- N1. A named fact has a nonblank, case-sensitive ordinal name. Within a store, the first write binds that name to its value type. Conflicting reads and writes fail without changing the stored value. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)
- N3. Each named write to the current floor records the author and returns a new EntryId, even for identical text. It replaces only that name on that floor and leaves type-based facts unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scope-acceptasync"></a>

#### AcceptAsync&lt;T&gt;

Makes the specified named entry from a direct child active on the current floor.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | [Fact](shared.md#type-focusbatyr-fact-1)&lt;T&gt; |
| id | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task

**Remarks**

Older versions can be accepted by ID. Acceptance preserves the original entry and its history.

**Requirements**

- N7. AcceptAsync activates only the named entry identified by the supplied EntryId on the receiving floor. It reuses the original entry with its ID, author, creation floor and history. Until acceptance, the child write leaves the receiving floor unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N8. AcceptAsync can select a child version that has already been replaced. Later child writes leave the accepted version active on the receiving floor. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N9. Sequential AcceptAsync calls for the same name make the last accepted entry active, even when acceptance reverses creation order. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N10. After AcceptAsync, named reads still select the nearest active entry. A child keeps its own override, a sibling can inherit the accepted version, and each unaccepted child value stays visible only in its own chain. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N11. A write on the receiving floor after AcceptAsync leaves the child's active entry and historical versions unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N12. AcceptAsync throws InvalidCastException for a different name, a different value type or a type-only entry, and KeyNotFoundException for an unknown ID or an entry from another store. Failed acceptance leaves the receiving floor unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N13. AcceptAsync throws InvalidOperationException when the entry was created on the receiving floor, under a different parent or on a deeper descendant, even if the direct child has accepted it. Failed acceptance leaves the receiving floor unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)
- N14. AcceptAsync throws InvalidOperationException for a default fact handle and OperationCanceledException for a canceled token, leaving the receiving floor unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedAcceptanceRequirements.cs)

<a id="type-focusbatyr-scope-withauthor"></a>

#### WithAuthor

Creates a separate handle that supplies the given author for named writes.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| author | string |

**Returns:** AuthoredScope

**Requirements**

- N6. WithAuthor binds an author to a separate handle for the same scope. Then, NextAsync and At preserve that author for named writes. Other handles and provider attribution remain unchanged. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scope-staleasync-c6ceed7a"></a>

#### StaleAsync&lt;T&gt;

Marks the current floor's active entry stale.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| author | string |
| ct | CancellationToken |

**Returns:** Task

**Requirements**

- A3. `scope.StaleAsync<T>(author)` and `scope.StaleAsync<T>(author, because)` mark the active entry on `scope`'s floor stale with author and optional cause `EntryId` (`ReadAsync<T>()` still returns its value, while the next `ResolveAsync<T>()` handles it as A2 handles an expired entry, on any floor); when `scope`'s floor has no active entry, `StaleAsync` is a no-op on `T`'s home floor and throws an error on any other floor. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-staleasync-06b663c8"></a>

#### StaleAsync&lt;T&gt;

Marks the current floor's active entry stale and records the cause.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| author | string |
| because | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task

**Requirements**

- A3. `scope.StaleAsync<T>(author)` and `scope.StaleAsync<T>(author, because)` mark the active entry on `scope`'s floor stale with author and optional cause `EntryId` (`ReadAsync<T>()` still returns its value, while the next `ResolveAsync<T>()` handles it as A2 handles an expired entry, on any floor); when `scope`'s floor has no active entry, `StaleAsync` is a no-op on `T`'s home floor and throws an error on any other floor. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-confirmasync"></a>

#### ConfirmAsync&lt;T&gt;

Confirms the current floor's active entry and resets its expiration.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| author | string |
| ct | CancellationToken |

**Returns:** Task

**Requirements**

- A5. `scope.ConfirmAsync<T>(author)` appends a confirmation with author and timestamp to the active entry on `scope`'s floor (restoring freshness if stale and resetting `StaleAfter` without running the provider); confirming when `scope`'s floor has no active entry throws an error. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-retractasync-22dbdaf0"></a>

#### RetractAsync&lt;T&gt;

Withdraws the current floor's active entry.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| author | string |
| ct | CancellationToken |

**Returns:** Task

**Requirements**

- A6. `scope.RetractAsync<T>(author)` and `scope.RetractAsync<T>(author, because)` withdraw the active entry on `scope`'s floor (falling back to any entry on a higher floor) while preserving history by `EntryId`; when `scope`'s floor has no active entry, `RetractAsync` is a no-op on `T`'s home floor and throws an error on any other floor. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-retractasync-ed023b2f"></a>

#### RetractAsync&lt;T&gt;

Withdraws the current floor's active entry and records the cause.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| author | string |
| because | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task

**Requirements**

- A6. `scope.RetractAsync<T>(author)` and `scope.RetractAsync<T>(author, because)` withdraw the active entry on `scope`'s floor (falling back to any entry on a higher floor) while preserving history by `EntryId`; when `scope`'s floor has no active entry, `RetractAsync` is a no-op on `T`'s home floor and throws an error on any other floor. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-readasync-200c574f"></a>

#### ReadAsync&lt;T&gt;

Reads a stored single value, including a stale value.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

**Requirements**

- F4. A fact written on a floor is visible from that floor and every floor below it, and never from its parent or a sibling floor. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F5. When several floors of a chain hold active entries of the same single-value kind, the floor nearest to the reader wins. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- N2. ReadAsync and ReadEntryAsync return null for a missing named fact without binding its type or invoking a provider. An empty string is a present value. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scope-readasync-4b4cc36c"></a>

#### ReadAsync&lt;T&gt;

Reads the nearest stored value of a named fact, or null if it is absent.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | [Fact](shared.md#type-focusbatyr-fact-1)&lt;T&gt; |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

**Requirements**

- F4. A fact written on a floor is visible from that floor and every floor below it, and never from its parent or a sibling floor. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F5. When several floors of a chain hold active entries of the same single-value kind, the floor nearest to the reader wins. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- N2. ReadAsync and ReadEntryAsync return null for a missing named fact without binding its type or invoking a provider. An empty string is a present value. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scope-readentryasync-7687dd59"></a>

#### ReadEntryAsync&lt;T&gt;

Reads a stored single entry, including a stale entry.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;?&gt;

**Requirements**

- K6. `ReadAsync<T>()`, `ReadEntryAsync<T>()`, and `ReadAllAsync<T>()` return only facts already stored in the chain without invoking any fact provider. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- N4. A passive named read selects the nearest visible version. A child write is invisible to its parent, siblings and other roots. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)
- A1. A fact without staleness rules stays fresh until replaced, marked stale, or retracted. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-readentryasync-19ec0a8b"></a>

#### ReadEntryAsync&lt;T&gt;

Reads the nearest stored entry of a named fact, or null if it is absent.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | [Fact](shared.md#type-focusbatyr-fact-1)&lt;T&gt; |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;?&gt;

**Requirements**

- K6. `ReadAsync<T>()`, `ReadEntryAsync<T>()`, and `ReadAllAsync<T>()` return only facts already stored in the chain without invoking any fact provider. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- N4. A passive named read selects the nearest visible version. A child write is invisible to its parent, siblings and other roots. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)
- A1. A fact without staleness rules stays fresh until replaced, marked stale, or retracted. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-readallasync"></a>

#### ReadAllAsync&lt;T&gt;

Reads stored accumulating entries in floor and append order.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Entry&lt;T&gt;&gt;&gt;

**Requirements**

- K5. Setting an `[Accumulates]` kind appends to `scope`'s floor in chronological order; `ReadAllAsync<T>()` and `GetAllAsync<T>()` return all active entries from root floor to leaf floor in order, while single-value `ReadAsync<T>()` and `ResolveAsync<T>()` on an `[Accumulates]` kind throw an error. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)

<a id="type-focusbatyr-scope-resolveasync"></a>

#### ResolveAsync&lt;T&gt;

Resolves a single value, invoking its provider when needed.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

**Requirements**

- D2. A closed service registered in `IServiceCollection` whose implementation type declares `[Provides]`, `[Provides<TView>]`, or `[Projects<TView>]` methods takes part as a provider or projection without `ProvidersFromAssemblyOf` or `ProjectionsFromAssemblyOf`, including a closed generic type, and is resolved by its registered service type. — [Source](../../tests/FocusBatyr.Tests/DiscoveryRequirements.cs)
- L2. Each provider call has a local area before parameter binding. Typed parameters and `IFacts` look there first, then in the calling local chain up to the first floor provider. A newly computed local result belongs to the requesting call. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- L4. A floor provider sees its own local results and reads floor facts from its home. It cannot inherit the caller's local results. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- L6. A cycle of local providers throws `FocusCycleException` with the cycle. An intervening floor provider starts its own local chain. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- L7. A local provider reading its own kind receives no previous version. A null result suppresses repeat computation in the same requesting call only. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- P3. A required parameter (`T`) whose fact cannot be obtained stops the provider: the provider does not run, and its kind is not produced. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P4. An optional parameter (`T?`) whose fact is absent arrives as `null`, and the provider runs. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P6. Inside the computation of kind `T`, reading `T` (as parameter `T?`, via `IFacts`, or through a projection) returns the previous version stored on its home floor (or `null` on first computation) without invoking `T`'s provider; declaring own kind `T` as a required non-nullable parameter fails at registration. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P8. A provider returning `null` writes no fact and is not invoked again on that floor within the same operation. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P9. A computed fact is written to its kind's declared home floor (`[LivesOn<TFloor>]`): a `Case` fact is computed once and reused by subsequent turns, while a `Turn` fact lives only on that turn. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P10. An active fact set on a floor below the kind's home floor overrides the provider (the provider does not run); a fact set above the home floor does not prevent the provider from computing on its home floor (and serves as fallback if the provider does not produce a value). — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P11. When a kind's home floor is not in the chain, its provider does not run; the kind is only read from floors present in the chain. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P12. Providers forming a dependency cycle fail with `FocusCycleException` naming the cycle instead of hanging. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P13. An exception thrown by a provider or projection is wrapped in `FocusException` naming the service and fact kind, preserving the inner exception. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- A7. When recomputing a stale entry on its home floor produces `null` or lacks a required input, the stale entry is withdrawn on its home floor so neither `ResolveAsync` nor `ReadAsync` serves the invalidated value. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)
- V6. An `IReadOnlyList<Text>` parameter on `[Provides<TView>]` resolves (via `ResolveAsync`, invoking providers for missing or stale kinds) every kind that has a `Text<TFact>` projection for `TView` except kinds requested by other parameters of the same method, projects all resulting non-`null` facts, and omits absent ones. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

<a id="type-focusbatyr-scope-resolverequiredasync"></a>

#### ResolveRequiredAsync&lt;T&gt;

Resolves a single value, invoking its provider when needed, or throws if it is unavailable.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T&gt;

**Requirements**

- P14. `ResolveAsync<T>()` computes the fact and its missing or stale dependencies on demand and returns `null` when unavailable; `ResolveRequiredAsync<T>()` and `ResolveRequiredEntryAsync<T>()` throw `FocusMissingFactException` with the `Explain` trace of why the fact could not be produced. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)

<a id="type-focusbatyr-scope-resolverequiredentryasync"></a>

#### ResolveRequiredEntryAsync&lt;T&gt;

Resolves a single entry, invoking its provider when needed, or throws if it is unavailable.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

**Requirements**

- P2. Providers are resolved from DI within the current operation's service scope; the author recorded on a computed entry is the provider class's type name. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- A4. When a kind is configured with `StaleBehavior.Cascade`, its entry is stale as soon as any input it was computed from is no longer the entry the chain serves (a newer version on any floor of the chain, an override on a lower floor, or a retraction). Before serving such a kind, `ResolveAsync<T>()` first refreshes its stale inputs (marked by `StaleAsync` or expired by `StaleAfter`) through `ResolveAsync`: an input whose refreshed entry keeps the same `EntryId` leaves the derived entry fresh, while an input recomputed into a new entry or withdrawn makes `ResolveAsync<T>()` recompute the derived entry. When configured with `StaleBehavior.NoAction` (the default), changes of its inputs leave the derived entry fresh. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-scope-getallasync"></a>

#### GetAllAsync&lt;T&gt;

Gets stored accumulating entries in floor and append order.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Entry&lt;T&gt;&gt;&gt;

**Requirements**

- P5. An `IReadOnlyList<T>` parameter for an `[Accumulates]` kind receives all active entries in order (empty list when none exist). — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)

<a id="type-focusbatyr-scope-as"></a>

#### As&lt;TView&gt;

Reads the current chain through the specified view's projections.

[Source](../../src/FocusBatyr/Scope.cs)

**Returns:** IFacts&lt;TView&gt;

**Requirements**

- D5. Every view named by `[Provides<TView>]`, `[Projects<TView>]`, `.AllowAsIs<TView, TFact>()`, `.Project<TView, TFact, TShown>()`, or `.Provide<TView, TFloor, TFact>()` is known without `ViewsFromAssemblyOf`. — [Source](../../tests/FocusBatyr.Tests/DiscoveryRequirements.cs)
- V1. `[Provides<TView>]` and `scope.As<TView>()` read every fact through `TView`'s projections; there are no global viewless projections — every projection names an explicit `TView` (a single method may carry multiple `[Projects<...>]` attributes to share logic across views). Raw `[Provides]` receives raw facts and fails at registration if it requests `Text` or `Text<TFact>`. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
- V4. Requesting a parameter (`TFact`, `TShown`, or `Text<TFact>`) in `[Provides<TView>]` when `TView` has no matching projection fails at registration (and throws `FocusConfigurationException` when called on `As<TView>()`). Duplicate projections for `(TView, TFact, TShown)` or two projections producing the same custom `TShown` for `TView` fail at registration. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
- E2. Every `[Provides<TView>]` execution and every `As<TView>().Resolve*Async` or `As<TView>().GetAllAsync` call records an `Episode`: the view type, each projected input (both explicit parameters and every item in `IReadOnlyList<Text>`), its source `EntryId`, the projection used, and any `Text` value produced; a computed fact links to that `EpisodeId`. Passive `As<TView>().Read*Async` calls (`ReadAsync`, `ReadEntryAsync`, `ReadAllAsync`, `ReadTextsAsync`) are read-only and record no episode. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
