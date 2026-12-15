# Scope

A handle to the chain of floors ending at the current floor.

[Library API](index.md) · [Reference](scope.reference.md)

## Operations

- [Then&lt;TFloor&gt;](scope.reference.md#type-focusbatyr-scope-then) — Opens a direct child floor, reusing it when the type and key match.

- [NextAsync&lt;TFloor&gt;](scope.reference.md#type-focusbatyr-scope-nextasync) — Opens the next sequential child floor of the specified type.

- [At&lt;TFloor&gt;](scope.reference.md#type-focusbatyr-scope-at) — Returns the chain ending at the specified floor type.

- [SetAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-setasync-d2c24b85) — Appends a fact to the current floor and returns the new version's ID.

- [SetAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-setasync-78c2ebf9) — Appends a single-value fact with a per-entry staleness period.

- [StaleAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-staleasync-c6ceed7a) — Marks the current floor's active entry stale.

- [StaleAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-staleasync-06b663c8) — Marks the current floor's active entry stale and records the cause.

- [ConfirmAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-confirmasync) — Confirms the current floor's active entry and resets its expiration.

- [RetractAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-retractasync-22dbdaf0) — Withdraws the current floor's active entry.

- [RetractAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-retractasync-ed023b2f) — Withdraws the current floor's active entry and records the cause.

- [ReadAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-readasync) — Reads a stored single value, including a stale value.

- [ReadEntryAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-readentryasync) — Reads a stored single entry, including a stale entry.

- [ReadAllAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-readallasync) — Reads stored accumulating entries in floor and append order.

- [ResolveAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-resolveasync) — Resolves a single value, invoking its provider when needed.

- [ResolveRequiredAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-resolverequiredasync) — Resolves a single value, invoking its provider when needed, or throws if it is unavailable.

- [ResolveRequiredEntryAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-resolverequiredentryasync) — Resolves a single entry, invoking its provider when needed, or throws if it is unavailable.

- [GetAllAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getallasync) — Gets stored accumulating entries in floor and append order.

- [As&lt;TView&gt;](scope.reference.md#type-focusbatyr-scope-as) — Reads the current chain through the specified view's projections.
