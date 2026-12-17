# ScopeStore

Owns the in-memory floors and entry history for a FocusBatyr registration.

[Library API](index.md) · [Reference](scopestore.reference.md)

## Operations

- [Open&lt;TFloor&gt;](scopestore.reference.md#type-focusbatyr-scopestore-open) — Opens a registered root floor, reusing it when the type and key match.

- [GetEntryAsync&lt;T&gt;](scopestore.reference.md#type-focusbatyr-scopestore-getentryasync-d3a640b0) — Retrieves a fact version by ID, including a version that has been replaced.

- [GetEntryAsync&lt;T&gt;](scopestore.reference.md#type-focusbatyr-scopestore-getentryasync-df1d78cb) — Retrieves the exact version of a named fact by ID, including a version that has been replaced.

- [ExplainAsync](scopestore.reference.md#type-focusbatyr-scopestore-explainasync) — Formats an entry's causal history, including providers, view episodes, and changes.
