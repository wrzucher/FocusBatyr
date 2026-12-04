# IFacts&lt;TView&gt;

Reads facts through the projections declared for TView.

[Library API](index.md) · [Reference](ifacts-dd9494ef.reference.md)

## Operations

- [ReadAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readasync) — Projects a stored single value, or returns null when absent.

- [ReadEntryAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readentryasync) — Projects a stored single entry, including a stale entry.

- [ReadAllAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readallasync) — Projects stored accumulating entries in floor and append order.

- [GetAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-getasync) — Projects a single value, computing the source when needed, or returns null when absent.

- [GetRequiredAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-getrequiredasync) — Projects a single value, computing the source when needed, or throws if it is unavailable.

- [GetRequiredEntryAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-getrequiredentryasync) — Projects a single entry, computing the source when needed, or throws if it is unavailable.

- [GetAllAsync&lt;T&gt;](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-getallasync) — Projects active accumulating entries in floor and append order.

- [ReadTextsAsync](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-readtextsasync) — Projects text from stored facts, including stale facts.

- [GetTextsAsync](ifacts-dd9494ef.reference.md#type-focusbatyr-ifacts-1-gettextsasync) — Computes missing or stale facts as needed and projects their text.
