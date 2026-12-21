# Scope reference

[Library API](index.md) · [Overview](scope.md)

## Operations

<a id="type-focusbatyr-scope"></a>

### Scope

[Source](../../src/FocusBatyr/Scope.cs)

An opened floor with access to its ancestors' facts and descriptions.

<a id="type-focusbatyr-scope-cancel"></a>

#### Cancel

Cancels this scope and the scopes and desks below it.

[Source](../../src/FocusBatyr/Scope.cs)

**Requirements**

- C4. `Scope.Cancel` cancels the scope's `Token`, its descendant scope tokens, and the desk tokens on those scopes. Ancestor and sibling scope tokens stay active. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)

<a id="type-focusbatyr-scope-open"></a>

#### Open

Opens the floor identified by its type and key under this scope.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| floor | IFloor | The floor to open. |

**Returns:** Scope

The opened scope.

**Requirements**

- P3. Concurrent calls to `Scope.Open` for the same floor type and key under the same parent return the same scope instance. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- F1. `Scope.Open` opens a root floor under the root scope and an `IFloor<TParent>` under its declared parent. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F2. `Scope.Open` throws `FocusException` when asked to open a child floor under a different parent type. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F5. After reopening a floor with `Scope.Open` using the same floor type and key under the same parent, a read through the reopened scope returns the fact written through the original scope. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- S4. `Scope.Open` does not call `IFactStore.LoadAsync`. The first `Scope.GetAsync` read loads the opened floor's saved facts. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)

<a id="type-focusbatyr-scope-desk-73bda23f"></a>

#### Desk

Opens a desk with the facts visible to the specialist.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| who | string | The specialist's name. |

**Returns:** Desk

The specialist's desk.

**Requirements**

- V1. `Scope.Desk` uses `[SeenBy]` to expose a fact to the listed specialists. A fact without a visibility setting is absent from automatically assembled desks.
- V2. `Scope.Desk` exposes a fact marked `[SeenBy(SeenByAttribute.Everyone)]` to any specialist.
- V3. `Scope.Desk` with an explicit fact list uses that list in place of automatic visibility. The list can include both class-based facts and named facts.
- S8. After a fresh root scope reopens a saved floor path, `Scope.Desk` creates a new desk for the same specialist with no reads inherited from the previous desk. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)
- S10. After a fresh root scope reopens a saved floor path, `Scope.Desk` uses the descriptions in the fresh scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take effect. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)

<a id="type-focusbatyr-scope-desk-c5cdb2b7"></a>

#### Desk

Opens a desk with an explicit list of facts.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| who | string | The specialist's name. |
| facts | FactKey[] | The facts on the desk. |

**Returns:** Desk

The specialist's desk.

**Requirements**

- V1. `Scope.Desk` uses `[SeenBy]` to expose a fact to the listed specialists. A fact without a visibility setting is absent from automatically assembled desks.
- V2. `Scope.Desk` exposes a fact marked `[SeenBy(SeenByAttribute.Everyone)]` to any specialist.
- V3. `Scope.Desk` with an explicit fact list uses that list in place of automatic visibility. The list can include both class-based facts and named facts.
- S8. After a fresh root scope reopens a saved floor path, `Scope.Desk` creates a new desk for the same specialist with no reads inherited from the previous desk. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)
- S10. After a fresh root scope reopens a saved floor path, `Scope.Desk` uses the descriptions in the fresh scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take effect. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)

<a id="type-focusbatyr-scope-getasync"></a>

#### GetAsync&lt;T&gt;

Reads the latest fact on the nearest floor that has it.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| key | FactKey&lt;T&gt;? | The named fact key, when reading by name. |

**Returns:** Task&lt;Fact&lt;T&gt;?&gt;

The current fact or null if it is absent.

**Requirements**

- P4. Concurrent first reads through `Scope.GetAsync` of the same floor share one call to `IFactStore.LoadAsync` for that floor. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- K8. `Scope.GetAsync` returns `null` for an absent fact and returns a fact with a `null` value after `Desk.PutAsync` explicitly writes that value. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K12. `Scope.GetAsync` and `Desk.GetAsync` return the latest decision for an accumulating fact. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- F3. After `Scope.Open`, `Scope.GetAsync` on a descendant returns the ancestor floor itself as a fact of the floor's type, with its original key. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F4. `Scope.GetAsync` reads a fact on the current floor or an ancestor floor. An ancestor or a sibling cannot read a fact written only on the current floor. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- M6. An absent fact read through `Scope.GetAsync` returns `null` without calling `IFactResolver.ResolveAsync` or raising `Scope.Missing`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- S1. With no registered `IFactStore`, a scope resolved after `AddFocusBatyr` serves facts written in the running process through `Scope.GetAsync`. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)
- S5. After a fresh root scope opens the same floor path in the same store, `Scope.GetAsync` restores the stored fact's ID, name, value, author, creation time, and references to its original inputs by ID and name. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)

<a id="type-focusbatyr-scope-getallasync"></a>

#### GetAllAsync&lt;T&gt;

Reads the current facts in write order on each floor, starting with the farthest floor.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| key | FactKey&lt;T?&gt;? | The named fact key, when reading by name. |

**Returns:** Task&lt;IReadOnlyList&lt;Fact&lt;T?&gt;&gt;&gt;

The facts in the floor chain.

**Requirements**

- P1. When 64 clients under one company each run 30 turns in parallel, every client can read all 30 of its accumulating messages through `Scope.GetAllAsync` and each turn can read its own answer through `Scope.GetAsync`. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- K5. `Scope.GetAllAsync` returns every decision written for an `[Accumulates]` fact in the current scope's floor chain. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K13. `Scope.GetAllAsync` and `Desk.GetAllAsync` return the decisions for an accumulating fact in write order on each floor, starting with the farthest floor. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-scope-findasync"></a>

#### FindAsync

Finds a fact by version ID, including a decision that has been superseded.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| id | Guid | The version ID. |

**Returns:** Task&lt;Fact?&gt;

The fact if found.

**Requirements**

- P7. After concurrent writes that reference the same floor fact, `Scope.FindAsync` on a fresh root can restore each decision and its original floor fact by ID. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- K6. `Scope.FindAsync` returns a superseded fact by its original `Fact.Id` after `Desk.PutAsync` replaces the current fact. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- S6. `Scope.FindAsync` uses `IFactStore.FindAsync` to recover a historical fact by ID when the fact has not been loaded into the current process's scopes. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)

<a id="type-focusbatyr-scope-isoutdatedasync"></a>

#### IsOutdatedAsync

Checks whether another author changed an input the decision directly relied on.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| fact | Fact | The decision to check against this scope. |

**Returns:** Task&lt;bool&gt;

Whether a direct input has changed.

**Requirements**

- O1. `Scope.IsOutdatedAsync` reports a decision as outdated when another author supplies a fact for a direct input recorded as an empty slot.
- O2. `Scope.IsOutdatedAsync` reports a decision as outdated when another author replaces a direct input with a new decision, even if its value is equal.
- O3. `Scope.IsOutdatedAsync` keeps a decision current when only an input of one of its direct inputs has changed. It reports the decision as outdated once that direct input is replaced.
- O4. `Scope.IsOutdatedAsync` ignores a replacement of a direct input when the replacing fact's author is the decision's own author.
- S7. After reopening the same floor path from persistent storage, `Scope.IsOutdatedAsync` still reports a decision as outdated when a previously empty input now has a fact. The saved `StoredFact.BasedOn` preserves that empty slot alongside references to actual facts. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)

<a id="type-focusbatyr-scope-declare"></a>

#### Declare

Declares a fact on this scope, inheriting settings left unspecified.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| name | string | The fact's name. |
| livesOn | Type? | The home floor type. |
| many | bool? | Whether decisions accumulate. |
| seenBy | IReadOnlyList&lt;string&gt;? | The specialists who see the fact on their automatic desks. |

**Requirements**

- D4. `Scope.Declare` applies the nearest description's supplied settings and takes omitted settings from the descriptions above it, including attributes discovered at registration. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D5. `Scope.Declare` can describe a new named fact with no attributed declaration, so a desk can write it by key and read it according to that description. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D6. `Scope.Declare` throws `FocusException` on a second description of the same fact on the same floor. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D7. With two attributed descriptions of the same fact in the assemblies supplied to `AddFocusBatyr`, resolving the root `Scope` throws `FocusException` under the same duplicate-description rule as `Scope.Declare`. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D8. Sibling turns can each use `Scope.Declare` to set different descriptions for the same fact. Declaring settings on a subsequent turn leaves the first turn's settings in effect on that turn. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- K9. `Scope.Declare` can change the home floor for a subsequent write. A previously written fact stays on its original floor. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-scope-token"></a>

#### Token

Gets the token canceled when this scope or one of its ancestors is canceled.

[Source](../../src/FocusBatyr/Scope.cs)

**Returns:** CancellationToken

**Requirements**

- S9. After a fresh root scope reopens a saved floor path, `Scope.Token` starts active even if the previous process canceled that floor. — [Source](../../tests/FocusBatyr.Tests/StorageRequirements.cs)
