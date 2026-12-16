# Entry&lt;T&gt; reference

[Library API](index.md) · [Overview](entry.md)

## Operations

<a id="type-focusbatyr-entry-1"></a>

### Entry&lt;T&gt;

[Source](../../src/FocusBatyr/Entry.cs)

A stored version of a fact and its write metadata.

<a id="type-focusbatyr-entry-1-id"></a>

#### Id

Gets the ID used to retrieve this version from the store.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** [EntryId](shared.md#type-focusbatyr-entryid)

<a id="type-focusbatyr-entry-1-value"></a>

#### Value

Gets the recorded fact value.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** T

<a id="type-focusbatyr-entry-1-author"></a>

#### Author

Gets the author recorded for the write.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** string

<a id="type-focusbatyr-entry-1-createdat"></a>

#### CreatedAt

Gets the UTC timestamp assigned by the store's clock.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** DateTimeOffset

<a id="type-focusbatyr-entry-1-isstale"></a>

#### IsStale

Gets whether this entry is stale on its floor.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** bool

**Requirements**

- A2. A fact with `[StaleAfter]` (or `staleAfter` on `SetAsync`) becomes stale after that period measured by `TimeProvider`. `ReadAsync<T>()` and `ReadEntryAsync<T>()` still return the expired entry, marked stale; `ResolveAsync<T>()` recomputes it on the kind's home floor when the kind has a provider, and otherwise treats the expired entry as absent: it reads further up the chain or from the home floor's provider, and returns `null` when neither yields a value. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-entry-1-inputids"></a>

#### InputIds

Gets the IDs of entries received or read by the computation.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** IReadOnlyList&lt;[EntryId](shared.md#type-focusbatyr-entryid)&gt;

**Requirements**

- L5. `StaleBehavior.Cascade` follows local inputs to the first floor entries. Repeated resolutions reuse the result until a floor input changes, then recompute it once. `InputIds` still refer to the original direct inputs. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- E1. Every `[Provides]` execution records the exact `EntryId`s of the facts it received or read. — [Source](../../tests/FocusBatyr.Tests/StalenessRequirements.cs)

<a id="type-focusbatyr-entry-1-desk"></a>

#### Desk

Gets the original text cards for this result. Null for projected entries, direct writes and providers without a view. Reading the desk runs no computations.

[Source](../../src/FocusBatyr/Entry.cs)

**Returns:** Desk?

**Requirements**

- E4. A raw `Entry<T>` produced through a view exposes that version's `Desk`. Its read-only `Cards` preserve each text, source `EntryId` and fact type in projection order. Reading an old desk runs no providers or projections. — [Source](../../tests/FocusBatyr.Tests/DeskRequirements.cs)
- E5. A view result with no text cards has an empty desk. Entries written directly, computed without a view or read through a projection have a null `Desk`. — [Source](../../tests/FocusBatyr.Tests/DeskRequirements.cs)
