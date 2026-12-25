# Scope

An opened floor with access to its ancestors' facts and descriptions.

[Library API](index.md) · [Reference](scope.reference.md)

## Operations

- [Project&lt;TRule, T&gt;](scope.reference.md#type-focusbatyr-scope-project) — Registers a named display for a specialist on this floor and its descendants during preparation.

- [Cancel](scope.reference.md#type-focusbatyr-scope-cancel) — Cancels this scope and the scopes and desks below it.

- [Open](scope.reference.md#type-focusbatyr-scope-open) — Opens the floor identified by its type and key under this scope.

- [Desk](scope.reference.md#type-focusbatyr-scope-desk-73bda23f) — Opens a desk with the facts visible to the specialist in ordinal name order.

- [Desk](scope.reference.md#type-focusbatyr-scope-desk-c5cdb2b7) — Opens a desk with facts in the supplied order.

- [Import&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-import-483ddfaa) — Imports an existing version on this floor before the first desk opens.

- [Import&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-import-c40a6e97) — Binds an existing version to load on the first explicit request on this floor or below.

- [GetAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getasync) — Reads the latest fact in memory on the nearest floor that has it.

- [GetAllAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getallasync) — Reads current facts in write order on each floor, starting with the farthest floor.

- [FindAsync](scope.reference.md#type-focusbatyr-scope-findasync) — Finds a version in memory on this floor or an ancestor, including superseded decisions.

- [Declare](scope.reference.md#type-focusbatyr-scope-declare) — Declares a fact on this scope, inheriting settings left unspecified.

- [Accumulates](scope.reference.md#type-focusbatyr-scope-accumulates) — Reports whether decisions for a fact accumulate in this scope.

- [IsOutdatedAsync](scope.reference.md#type-focusbatyr-scope-isoutdatedasync) — Checks for changes to direct inputs among the versions available in this turn.

- [UnseenAsync](scope.reference.md#type-focusbatyr-scope-unseenasync) — Reports replacements and later items from other authors using only this turn's memory.

- [Token](scope.reference.md#type-focusbatyr-scope-token) — Gets the token canceled when this scope or one of its ancestors is canceled.
