# IFacts

Reads facts within the current chain and operation.

[Library API](index.md) · [Reference](ifacts-8baa54ce.reference.md)

## Operations

- [ReadAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-readasync) — Reads a stored single value, including a stale value.

- [ReadEntryAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-readentryasync) — Reads a stored single entry, including a stale entry.

- [ReadAllAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-readallasync) — Reads stored accumulating entries in floor and append order.

- [ResolveAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-resolveasync) — Resolves a single value, invoking its provider when needed.

- [ResolveRequiredAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-resolverequiredasync) — Resolves a single value, invoking its provider when needed, or throws if it is unavailable.

- [ResolveRequiredEntryAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-resolverequiredentryasync) — Resolves a single entry, invoking its provider when needed, or throws if it is unavailable.

- [GetAllAsync&lt;T&gt;](ifacts-8baa54ce.reference.md#type-focusbatyr-ifacts-getallasync) — Gets stored accumulating entries in floor and append order.
