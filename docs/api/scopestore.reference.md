# ScopeStore reference

[Library API](index.md) · [Overview](scopestore.md)

## Operations

<a id="type-focusbatyr-scopestore"></a>

### ScopeStore

[Source](../../src/FocusBatyr/ScopeStore.cs)

Owns the in-memory floors and entry history for a FocusBatyr registration.

<a id="type-focusbatyr-scopestore-open"></a>

#### Open&lt;TFloor&gt;

Opens a registered root floor, reusing it when the type and key match.

[Source](../../src/FocusBatyr/ScopeStore.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | string |

**Returns:** Scope

**Requirements**

- D1. The configuration is built and validated when `ScopeStore` is first resolved, from the final `IServiceCollection`; a service registered before or after `AddFocusBatyr` takes part, and declaration errors are thrown at that resolution. — [Source](../../tests/FocusBatyr.Tests/DiscoveryRequirements.cs)
- D4. Open generic and keyed registrations are ignored unless their implementation type declares `[Provides]`, `[Provides<TView>]`, or `[Projects<TView>]`, in which case building the configuration fails, naming the registration; building also fails, naming both registrations, when every registration of such an implementation is shadowed by a later registration of the same service type with a different implementation. — [Source](../../tests/FocusBatyr.Tests/DiscoveryRequirements.cs)

<a id="type-focusbatyr-scopestore-getentryasync-d3a640b0"></a>

#### GetEntryAsync&lt;T&gt;

Retrieves a fact version by ID, including a version that has been replaced.

[Source](../../src/FocusBatyr/ScopeStore.cs)

**Parameters**

| Name | Type |
| --- | --- |
| id | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

**Requirements**

- N5. GetEntryAsync with a named fact and its EntryId returns the original version and author without invoking a provider or changing the current version. A different name, a different value type or a type-only lookup cannot retrieve that named version. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scopestore-getentryasync-df1d78cb"></a>

#### GetEntryAsync&lt;T&gt;

Retrieves the exact version of a named fact by ID, including a version that has been replaced.

[Source](../../src/FocusBatyr/ScopeStore.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | [Fact](shared.md#type-focusbatyr-fact-1)&lt;T&gt; |
| id | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

**Requirements**

- N5. GetEntryAsync with a named fact and its EntryId returns the original version and author without invoking a provider or changing the current version. A different name, a different value type or a type-only lookup cannot retrieve that named version. — [Source](../../tests/FocusBatyr.Tests/NamedFactRequirements.cs)

<a id="type-focusbatyr-scopestore-explainasync"></a>

#### ExplainAsync

Formats an entry's causal history, including providers, view episodes, and changes.

[Source](../../src/FocusBatyr/ScopeStore.cs)

**Parameters**

| Name | Type |
| --- | --- |
| entryId | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task&lt;string&gt;

**Requirements**

- L3. After a call returns, its private entries remain reachable by `EntryId` and in `ExplainAsync`. Ordinary reads and sibling calls cannot see them. Resolving a local kind directly from a scope returns it for that operation only. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- E3. `ExplainAsync(entryId)` formats the causal tree down to external givens: providers, episodes and shown texts, staleness causes (`because`), confirmations, and retractions. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
