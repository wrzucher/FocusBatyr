# Scope reference

[Library API](index.md) · [Overview](scope.md)

## Operations

<a id="type-focusbatyr-scope"></a>

### Scope

[Source](../../src/FocusBatyr/Scope.Cards.cs)

An opened floor with access to its ancestors' facts and descriptions.

<a id="type-focusbatyr-scope-project"></a>

#### Project&lt;TRule, T&gt;

Registers a named display for a specialist on this floor and its descendants during preparation.

[Source](../../src/FocusBatyr/Scope.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |
| card | FactKey&lt;T?&gt; |
| rule | FactKey&lt;TRule?&gt; |
| build | Func&lt;TRule?, IProjection&lt;T?&gt;, Task&gt; |

**Remarks**

The rule and every source must be visible to the receiving desk.

**Requirements**

- R8. `Scope.Project` replaces the direct display for the named specialist even when the rule has no value. Other specialists keep their own display. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R11. `Scope.Project` distinguishes names with the same value type and rejects a conflicting type for an existing card name. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R13. `Scope.Project` lets a nearer floor replace an inherited display of the same type. A duplicate on one floor fails, and different specialists can use different display types. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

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

| Name | Type |
| --- | --- |
| floor | IFloor |

**Returns:** Scope

**Requirements**

- P3. Calls to `Scope.Open` for the same address return the same scope object while it is reachable, including concurrent opens. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- P9. `Scope.Open` retains child scopes and their facts for the run. After the service scope ends, 10,000 clients, their turns and their desks are collectible. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- F1. `Scope.Open` opens a root floor under the root scope and an `IFloor<TParent>` under its declared parent. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F2. `Scope.Open` throws `FocusException` when asked to open a child floor under a different parent type. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F5. After reopening a floor with `Scope.Open` using the same floor type and key under the same parent, a read through the reopened scope returns the fact written through the original scope. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- F7. `AddFocusBatyr` rejects floor types with duplicate short names so that their `Scope.Open` addresses are unambiguous. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- S4. `Scope.Open`, `Scope.GetAsync`, `Scope.GetAllAsync` and `Scope.FindAsync` perform no archive I/O, even for facts saved at the same address in a previous run.

<a id="type-focusbatyr-scope-desk-73bda23f"></a>

#### Desk

Opens a desk with the facts visible to the specialist in ordinal name order.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |

**Returns:** Desk

**Requirements**

- P10. A `Scope.Desk` that has taken an input is collectible after its caller drops it, even if its scope is still reachable and the desk was never canceled. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- V1. `Scope.Desk` uses `[SeenBy]` to expose a fact to the listed specialists. A fact without a visibility setting is absent from automatically assembled desks.
- V2. `Scope.Desk` exposes a fact marked `[SeenBy(SeenByAttribute.Everyone)]` to any specialist.
- V3. `Scope.Desk` with an explicit fact list uses that list in place of automatic visibility. The list can include both class-based facts and named facts.
- S8. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` creates a new desk for the same specialist with no reads inherited from the previous desk.
- S10. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` uses the descriptions in the fresh scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take effect.

<a id="type-focusbatyr-scope-desk-c5cdb2b7"></a>

#### Desk

Opens a desk with facts in the supplied order.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| who | string |
| facts | FactKey[] |

**Returns:** Desk

**Requirements**

- P10. A `Scope.Desk` that has taken an input is collectible after its caller drops it, even if its scope is still reachable and the desk was never canceled. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- V1. `Scope.Desk` uses `[SeenBy]` to expose a fact to the listed specialists. A fact without a visibility setting is absent from automatically assembled desks.
- V2. `Scope.Desk` exposes a fact marked `[SeenBy(SeenByAttribute.Everyone)]` to any specialist.
- V3. `Scope.Desk` with an explicit fact list uses that list in place of automatic visibility. The list can include both class-based facts and named facts.
- S8. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` creates a new desk for the same specialist with no reads inherited from the previous desk.
- S10. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` uses the descriptions in the fresh scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take effect.

<a id="type-focusbatyr-scope-import-483ddfaa"></a>

#### Import&lt;T&gt;

Imports an existing version on this floor before the first desk opens.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | Fact&lt;T?&gt; |

**Requirements**

- I1. `Scope.Import` preserves append order for accumulating facts, ignores identical versions and rejects conflicting data for the same ID. — [Source](../../tests/FocusBatyr.Tests/ImportRequirements.cs)
- I2. `Scope.Import` checks the declared home floor for both supplied versions and deferred imports. — [Source](../../tests/FocusBatyr.Tests/ImportRequirements.cs)
- I3. Opening the first `Desk` closes both forms of `Scope.Import` across the run, including on newly opened floors. Registered loaders remain available. — [Source](../../tests/FocusBatyr.Tests/ImportRequirements.cs)
- S5. `Fact<T>.Restore` and `Scope.Import` preserve the ID, name, value, author, timestamp and ordered direct references without reading or writing the archive.

<a id="type-focusbatyr-scope-import-c40a6e97"></a>

#### Import&lt;T&gt;

Binds an existing version to load on the first explicit request on this floor or below.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T?&gt; |
| load | Func&lt;CancellationToken, Task&lt;Fact&lt;T?&gt;?&gt;&gt; |

**Requirements**

- I1. `Scope.Import` preserves append order for accumulating facts, ignores identical versions and rejects conflicting data for the same ID. — [Source](../../tests/FocusBatyr.Tests/ImportRequirements.cs)
- I2. `Scope.Import` checks the declared home floor for both supplied versions and deferred imports. — [Source](../../tests/FocusBatyr.Tests/ImportRequirements.cs)
- I3. Opening the first `Desk` closes both forms of `Scope.Import` across the run, including on newly opened floors. Registered loaders remain available. — [Source](../../tests/FocusBatyr.Tests/ImportRequirements.cs)
- S5. `Fact<T>.Restore` and `Scope.Import` preserve the ID, name, value, author, timestamp and ordered direct references without reading or writing the archive.

<a id="type-focusbatyr-scope-getasync"></a>

#### GetAsync&lt;T&gt;

Reads the latest fact in memory on the nearest floor that has it.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T&gt;? |

**Returns:** Task&lt;Fact&lt;T&gt;?&gt;

**Requirements**

- K8. `Scope.GetAsync` returns `null` for an absent fact and returns a fact with a `null` value after `Desk.PutAsync` explicitly writes that value. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K12. `Scope.GetAsync` and `Desk.GetAsync` return the latest decision for an accumulating fact. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K17. A name already used for a string fact cannot be read or written with an incompatible type in the same scope. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- F4. `Scope.GetAsync` reads a fact on the current floor or an ancestor floor. An ancestor or a sibling cannot read a fact written only on the current floor. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- M6. `Scope.GetAsync` and `Scope.GetAllAsync` use memory alone and raise no `Scope.Missing` event. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- S1. Without an `IFactStore`, `Scope.GetAsync` serves facts written in the same run.
- S11. `AddFocusBatyr` shares one root within a service scope. Two service scopes using the same archive and address have independent working memory.

<a id="type-focusbatyr-scope-getallasync"></a>

#### GetAllAsync&lt;T&gt;

Reads current facts in write order on each floor, starting with the farthest floor.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T?&gt;? |

**Returns:** Task&lt;IReadOnlyList&lt;Fact&lt;T?&gt;&gt;&gt;

**Requirements**

- P1. When 64 clients under one company each run 30 turns in parallel, every client can read all 30 of its accumulating messages through `Scope.GetAllAsync` and each turn can read its own answer through `Scope.GetAsync`. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- K5. `Scope.GetAllAsync` returns every decision written for an `[Accumulates]` fact in the current scope's floor chain. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K13. `Scope.GetAllAsync` and `Desk.GetAllAsync` return the decisions for an accumulating fact in write order on each floor, starting with the farthest floor. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-scope-findasync"></a>

#### FindAsync

Finds a version in memory on this floor or an ancestor, including superseded decisions.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| id | Guid |

**Returns:** Task&lt;Fact?&gt;

**Requirements**

- K6. `Scope.FindAsync` returns a superseded fact by its original `Fact.Id` after `Desk.PutAsync` replaces the current fact. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-scope-declare"></a>

#### Declare

Declares a fact on this scope, inheriting settings left unspecified.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| name | string |
| livesOn | Type? |
| many | bool? |
| seenBy | IReadOnlyList&lt;string&gt;? |

**Requirements**

- D4. `Scope.Declare` applies the nearest description's supplied settings and takes omitted settings from the descriptions above it, including attributes discovered at registration. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D5. `Scope.Declare` can describe a new named fact with no attributed declaration, so a desk can write it by key and read it according to that description. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D6. `Scope.Declare` throws `FocusException` on a second description of the same fact on the same floor. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D7. With two attributed descriptions of the same fact in the assemblies supplied to `AddFocusBatyr`, resolving the root `Scope` throws `FocusException` under the same duplicate-description rule as `Scope.Declare`. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D8. Sibling turns can each use `Scope.Declare` to set different descriptions for the same fact. Declaring settings on a subsequent turn leaves the first turn's settings in effect on that turn. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- K9. `Scope.Declare` can change the home floor for a subsequent write. A previously written fact stays on its original floor. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-scope-accumulates"></a>

#### Accumulates

Reports whether decisions for a fact accumulate in this scope.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | FactKey |

**Returns:** bool

**Requirements**

- D9. `Scope.Accumulates` returns `true` for a fact type marked with `[Accumulates]`. — [Source](../../tests/FocusBatyr.Tests/AccumulationRequirements.cs)
- D10. `Scope.Accumulates` returns `true` for a named fact whose `FactKey<T>` field is marked with `[Accumulates]`. — [Source](../../tests/FocusBatyr.Tests/AccumulationRequirements.cs)
- D11. `Scope.Accumulates` returns `true` for a fact declared with `many: true` on the current floor. — [Source](../../tests/FocusBatyr.Tests/AccumulationRequirements.cs)
- D12. `Scope.Accumulates` inherits the setting from a floor above when the local description omits `many`. — [Source](../../tests/FocusBatyr.Tests/AccumulationRequirements.cs)
- D13. `Scope.Accumulates` returns `false` when a local `many: false` overrides an inherited `true` setting. — [Source](../../tests/FocusBatyr.Tests/AccumulationRequirements.cs)
- D14. `Scope.Accumulates` returns `false` for an undescribed fact. — [Source](../../tests/FocusBatyr.Tests/AccumulationRequirements.cs)

<a id="type-focusbatyr-scope-isoutdatedasync"></a>

#### IsOutdatedAsync

Checks for changes to direct inputs among the versions available in this turn.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | Fact |

**Returns:** Task&lt;bool&gt;

**Requirements**

- O1. `Scope.IsOutdatedAsync` reports a decision as outdated when another author supplies a fact for a direct input recorded as an empty slot.
- O2. `Scope.IsOutdatedAsync` reports a decision as outdated when another author replaces a direct input with a new decision, even if its value is equal.
- O3. `Scope.IsOutdatedAsync` keeps a decision current when only an input of one of its direct inputs has changed. It reports the decision as outdated once that direct input is replaced.
- O4. `Scope.IsOutdatedAsync` ignores a replacement of a direct input when the replacing fact's author is the decision's own author.
- O9. `Scope.IsOutdatedAsync` reports an answer as outdated when an unseen buyer message precedes a newer message written by the answer's own author. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O10. `Scope.IsOutdatedAsync` reports an answer as outdated when an accumulating input gains an unseen item on a farther floor while the nearer floor's latest item stays the same. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)

<a id="type-focusbatyr-scope-unseenasync"></a>

#### UnseenAsync

Reports replacements and later items from other authors using only this turn's memory.

[Source](../../src/FocusBatyr/Scope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | Fact |

**Returns:** Task&lt;IReadOnlyList&lt;Fact&gt;&gt;

**Requirements**

- O5. `Scope.UnseenAsync` returns the replacement of a single current input with its own direct inputs restored. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O6. `Scope.UnseenAsync` returns a fact from another author that fills a recorded empty slot. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O7. `Scope.UnseenAsync` returns the current null-valued fact when another author withdraws a direct input. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O8. `Scope.UnseenAsync` returns an empty list for a current decision, and `Scope.IsOutdatedAsync` returns false for it. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O12. After `Desk.GetAsync` takes only the latest item of an accumulating input, `Scope.UnseenAsync` excludes the earlier items on its floor and returns new items from other authors. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O13. `Scope.UnseenAsync` returns the same ordered changes after explicit import of the decision and its input history in a fresh run. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O14. For an accumulating input on a floor the author did not take from, `Scope.UnseenAsync` includes all otherwise unseen items nearer than the nearest taken floor and only items created after the earliest taken item on farther floors. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O15. On a floor with a taken item, `Scope.UnseenAsync` uses append order even when an unseen item was created before the taken item. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O17. `Scope.UnseenAsync` and `Scope.IsOutdatedAsync` do not infer a change from an unavailable input or read the archive to reconstruct it. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)

<a id="type-focusbatyr-scope-token"></a>

#### Token

Gets the token canceled when this scope or one of its ancestors is canceled.

[Source](../../src/FocusBatyr/Scope.Cards.cs)

**Returns:** CancellationToken

**Requirements**

- S9. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Token` starts active even if the previous process canceled that floor.
