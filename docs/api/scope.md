# Scope

An opened floor with access to its ancestors' facts and descriptions.

[Library API](index.md) · [Reference](scope.reference.md)

## Operations

- [Open](scope.reference.md#type-focusbatyr-scope-open) — Opens the floor identified by its type and key under this scope.

- [Desk](scope.reference.md#type-focusbatyr-scope-desk-73bda23f) — Opens a desk with the facts visible to the specialist.

- [Desk](scope.reference.md#type-focusbatyr-scope-desk-c5cdb2b7) — Opens a desk with an explicit list of facts.

- [GetAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getasync) — Reads the latest fact on the nearest floor that has it.

- [GetAllAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getallasync) — Reads the current facts in write order on each floor, starting with the farthest floor.

- [FindAsync](scope.reference.md#type-focusbatyr-scope-findasync) — Finds a fact by version ID, including a decision that has been superseded.

- [Declare](scope.reference.md#type-focusbatyr-scope-declare) — Declares a fact on this scope, inheriting settings left unspecified.
