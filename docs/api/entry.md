# Entry&lt;T&gt;

A stored version of a fact and its write metadata.

[Library API](index.md) · [Reference](entry.reference.md)

## Operations

- [Id](entry.reference.md#type-focusbatyr-entry-1-id) — Gets the ID used to retrieve this version from the store.

- [Value](entry.reference.md#type-focusbatyr-entry-1-value) — Gets the recorded fact value.

- [Author](entry.reference.md#type-focusbatyr-entry-1-author) — Gets the author recorded for the write.

- [CreatedAt](entry.reference.md#type-focusbatyr-entry-1-createdat) — Gets the UTC timestamp assigned by the store's clock.

- [IsStale](entry.reference.md#type-focusbatyr-entry-1-isstale) — Gets whether this entry is stale on its floor.

- [InputIds](entry.reference.md#type-focusbatyr-entry-1-inputids) — Gets the IDs of entries received or read by the computation.

- [Desk](entry.reference.md#type-focusbatyr-entry-1-desk) — Gets the original text cards for this result. Null for projected entries, direct writes and providers without a view. Reading the desk runs no computations.
