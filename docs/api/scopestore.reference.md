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

<a id="type-focusbatyr-scopestore-getentryasync"></a>

#### GetEntryAsync&lt;T&gt;

Retrieves a fact version by ID, including a version that has been replaced.

[Source](../../src/FocusBatyr/ScopeStore.cs)

**Parameters**

| Name | Type |
| --- | --- |
| id | [EntryId](shared.md#type-focusbatyr-entryid) |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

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

- E3. `ExplainAsync(entryId)` formats the causal tree down to external givens: providers, episodes and shown texts, staleness causes (`because`), confirmations, and retractions. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
