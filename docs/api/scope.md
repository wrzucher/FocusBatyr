# Scope

An opened floor with access to its ancestors' facts and descriptions.

[Library API](index.md) · [Reference](scope.reference.md)

## Operations

- [Cancel](scope.reference.md#type-focusbatyr-scope-cancel) — Cancels this scope and the scopes and desks below it.

- [Open](scope.reference.md#type-focusbatyr-scope-open) — Opens the floor identified by its type and key under this scope.

- [Desk](scope.reference.md#type-focusbatyr-scope-desk-73bda23f) — Opens a desk with the facts visible to the specialist in ordinal name order.

- [Desk](scope.reference.md#type-focusbatyr-scope-desk-c5cdb2b7) — Opens a desk with facts in the supplied order.

- [GetAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getasync) — Reads the latest fact on the nearest floor that has it.

- [GetAllAsync&lt;T&gt;](scope.reference.md#type-focusbatyr-scope-getallasync) — Reads the current facts in write order on each floor, starting with the farthest floor.

- [FindAsync](scope.reference.md#type-focusbatyr-scope-findasync) — Finds a fact by version ID, including a decision that has been superseded.

- [IsOutdatedAsync](scope.reference.md#type-focusbatyr-scope-isoutdatedasync) — Checks whether another author changed an input the decision directly relied on.

- [UnseenAsync](scope.reference.md#type-focusbatyr-scope-unseenasync) — Returns the current replacements and accumulating items the decision's author did not take.

- [Declare](scope.reference.md#type-focusbatyr-scope-declare) — Declares a fact on this scope, inheriting settings left unspecified.

- [Accumulates](scope.reference.md#type-focusbatyr-scope-accumulates) — Reports whether decisions for a fact accumulate in this scope.

- [Token](scope.reference.md#type-focusbatyr-scope-token) — Gets the token canceled when this scope or one of its ancestors is canceled.
