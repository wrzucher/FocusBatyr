# IFactStore

An optional diagnostic archive. Working reads use the current turn's memory.

[Library API](index.md) · [Reference](ifactstore.reference.md)

## Operations

- [SaveAsync&lt;T&gt;](ifactstore.reference.md#type-focusbatyr-ifactstore-saveasync) — Persists a new version and its direct references before publishing it in the turn.

- [FindManyAsync](ifactstore.reference.md#type-focusbatyr-ifactstore-findmanyasync) — Looks up exact versions in request order, retaining duplicates and reporting empty or missing slots as null. A recorded null value still has a fact. Incompatible schemas and storage failures must surface as errors.

## Models

- [FactLookup](ifactstore.reference.md#type-focusbatyr-factlookup) — Pairs a requested version with its archived fact, or null for an unavailable version.
