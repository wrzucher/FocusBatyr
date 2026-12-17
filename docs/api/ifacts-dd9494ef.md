# IFacts&lt;TView&gt;

Reads facts through the projections declared for TView.

[Library API](index.md) · [Reference](ifacts-dd9494ef.reference.md)

## Operations

- [ReadAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readasync) — Projects a stored single value, or returns null when absent.

- [ReadEntryAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readentryasync) — Projects a stored single entry, including a stale entry.

- [ReadAllAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readallasync) — Projects stored accumulating entries in floor and append order.

- [ResolveAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-resolveasync) — Projects a single value, computing the source when needed, or returns null when absent.

- [ResolveRequiredAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-resolverequiredasync) — Projects a single value, computing the source when needed, or throws if it is unavailable.

- [ResolveRequiredEntryAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-resolverequiredentryasync) — Projects a single entry, computing the source when needed, or throws if it is unavailable.

- [GetAllAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-getallasync) — Projects stored accumulating entries and records a view episode without running a fact provider.

- [ReadTextsAsync](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readtextsasync) — Projects text from stored facts, including stale facts.

- [ResolveTextsAsync](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-resolvetextsasync) — Computes missing or stale facts as needed and projects their text.
