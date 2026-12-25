# Desk reference

[Library API](index.md) · [Overview](desk.md)

## Operations

<a id="type-focusbatyr-desk"></a>

### Desk

[Source](../../src/FocusBatyr/Desk.Cards.cs)

A specialist's list of available facts and the inputs and outputs of one call.

<a id="type-focusbatyr-desk-peekcardsasync-282a3424"></a>

#### PeekCardsAsync

Browses all visible cards from memory in desk order without recording inputs.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Returns:** Task&lt;IReadOnlyList&lt;Card&gt;&gt;

**Requirements**

- R1. `Desk.PeekCardsAsync` shows visible facts directly in desk order with their typed values, one source each and no rule. Peeking takes nothing. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R5. `Desk.PeekCardsAsync` hides incomplete cards without loading inputs. Opening a card explicitly loads only the inputs its rule reads. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R9. `Desk.PeekCardsAsync` rebuilds only projections whose inputs or rule changed. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R15. `Desk.PeekCardsAsync` hides a pending local source even when an ancestor has a value and the builder catches the interrupted read. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-desk-peekcardsasync-8fc9b090"></a>

#### PeekCardsAsync&lt;T&gt;

Browses the rows of one display from memory without recording inputs.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T?&gt; |

**Returns:** Task&lt;IReadOnlyList&lt;Card&lt;T?&gt;&gt;&gt;

**Requirements**

- R1. `Desk.PeekCardsAsync` shows visible facts directly in desk order with their typed values, one source each and no rule. Peeking takes nothing. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R5. `Desk.PeekCardsAsync` hides incomplete cards without loading inputs. Opening a card explicitly loads only the inputs its rule reads. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R9. `Desk.PeekCardsAsync` rebuilds only projections whose inputs or rule changed. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R15. `Desk.PeekCardsAsync` hides a pending local source even when an ancestor has a value and the builder catches the interrupted read. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-desk-opencardsasync"></a>

#### OpenCardsAsync&lt;T&gt;

Loads requested inputs and browses the resulting rows without taking any.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T?&gt; |

**Returns:** Task&lt;IReadOnlyList&lt;Card&lt;T?&gt;&gt;&gt;

**Requirements**

- R16. `Desk.OpenCardsAsync` loads the requested display without taking it. `IProjection.ReadAllAsync` includes newly appended entries and each row cites only its own entry. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-desk-take"></a>

#### Take

Records a card from this desk using the exact versions originally shown.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| card | Card |

**Requirements**

- R2. `Desk.Take` records the exact sources and rule shown on this desk even after a new version arrives. It rejects a card from another desk. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-desk-getcardasync"></a>

#### GetCardAsync&lt;T&gt;

Opens and takes a single card, loading requested inputs on demand.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T?&gt; |

**Returns:** Task&lt;Card&lt;T?&gt;?&gt;

Null for an empty display. A display with multiple rows requires explicit selection.

**Requirements**

- R3. `Desk.GetCardAsync` takes a single card. It records the observations behind an empty result and rejects multiple results without taking any of them. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R10. `Desk.GetCardAsync` rejects inaccessible inputs before loading them and never substitutes a version from another client. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R12. `Desk.GetCardAsync` records the rule and all observed single inputs when a projection emits no rows. Peeking at that display records nothing. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R18. `Desk.GetCardAsync` reports a missing direct input once. A preview of the same empty display is silent. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-desk-cancel"></a>

#### Cancel

Cancels this desk.

[Source](../../src/FocusBatyr/Desk.cs)

**Requirements**

- C5. `Desk.Cancel` cancels only that desk's `Token`. Its scope and other desks stay active. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)

<a id="type-focusbatyr-desk-getasync"></a>

#### GetAsync&lt;T&gt;

Reads one fact on the desk and records it as an input.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T&gt;? |

**Returns:** Task&lt;Fact&lt;T&gt;?&gt;

**Requirements**

- P6. Canceling one desk waiting on a deferred import leaves the shared load running for the other desk. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- M13. A deferred client price hides the company price until an explicit read resolves the nearer source. A preview records neither the company price nor an empty slot. — [Source](../../tests/FocusBatyr.Tests/DeferredPriceRequirements.cs)
- M14. A missing client price reveals the company price on the same request. The desk takes only the returned version. — [Source](../../tests/FocusBatyr.Tests/DeferredPriceRequirements.cs)
- M15. Canceling a second reader stops its wait even while the shared loader is executing synchronous work. — [Source](../../tests/FocusBatyr.Tests/DeferredPriceRequirements.cs)
- V4. `Desk.GetAsync` throws `FocusException` for a request outside the desk's fact list.
- K2. `Desk.GetAsync` reads two class-based facts independently when their distinct types wrap values of the same type. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K3. `Desk.GetAsync` reads named facts by their `FactKey<T>`. Two keys with different names can identify separate facts of the same value type. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- M1. `Desk.GetAsync` waits for the requested key's deferred import, takes its original version without saving it, and raises no `Scope.Missing` event. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M2. After a deferred import returns `null`, `Desk.GetAsync` reports `Scope.Missing` for the requesting desk and key. Further requests reuse the confirmed absence. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M3. Without a deferred import, an allowed request for an absent fact through `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key and returns `null`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M4. `Desk.GetAsync` returns an existing withdrawal without calling the loader or raising `Scope.Missing`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M7. `Desk.GetAsync` raises `Scope.Missing` on the requesting desk's scope and on every ancestor scope when the requested fact remains absent. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M8. `Desk.GetAsync` propagates a loader failure unchanged without reporting absence or retrying automatically. A later explicit request can retry. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M9. `Desk.GetAsync` checks access before loading and rejects a returned version with a different name. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M10. A version written during a deferred import takes precedence over the late result, including when the write is a withdrawal. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M11. Deferred imports are shared by desks on the same floor and remain independent across clients and service scopes. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M12. Canceling the floor cancels the deferred import and its waiting `Desk.GetAsync` request. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- S12. `Desk.GetAsync` takes a summary with 10,000 references without loading its inputs. A diagnostic lookup of 20 selected references uses one archive request.

<a id="type-focusbatyr-desk-getallasync"></a>

#### GetAllAsync

Reads visible values in desk order and records all observations, including empty slots.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** Task&lt;IReadOnlyList&lt;Fact&gt;&gt;

**Requirements**

- V7. `Desk.GetAllAsync` returns facts in ordinal name order on an automatic desk and in the supplied name order on an explicit desk. Decisions of one accumulating name keep their write order within a floor, and `Fact.BasedOn` retains the same order.
- V5. `Desk.GetAllAsync` returns the available facts on the desk in one read, including all current decisions for a visible accumulating fact.
- V6. `Desk.GetAllAsync` leaves out facts whose value is `null`. The next `Desk.PutAsync` records those facts as taken in `Fact.BasedOn`.
- M5. `Desk.GetAllAsync` omits absent facts without calling loaders or raising `Scope.Missing`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- S13. `Desk.GetAllAsync` reads only visible facts from memory, without consulting the archive.

<a id="type-focusbatyr-desk-changesasync"></a>

#### ChangesAsync

Streams the facts not yet taken and follows their changes within this turn.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| ct | CancellationToken | A token that ends the stream with System.OperationCanceledException. |

**Returns:** IAsyncEnumerable&lt;Fact&gt;

**Remarks**

The watch survives desk cancellation. Canceling its scope ends the stream normally.

**Requirements**

- W17. When a deferred local message loads or a local write takes precedence, `Desk.ChangesAsync` reveals the older messages from higher floors and the local message exactly once in floor order.
- W1. `Desk.ChangesAsync` first returns the current cards on a fresh desk in desk order. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W2. `Desk.ChangesAsync` first returns the current cards the specialist has yet to take. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W3. `Desk.ChangesAsync` follows a changed card, a newly available card, and a withdrawal of a card it has shown. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W4. `Desk.ChangesAsync` returns the specialist's own cards both at the start and after a new write. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W5. `Desk.ChangesAsync` returns a withdrawal once for a card already taken or shown. Null items of accumulating facts and withdrawals of unknown cards are omitted. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W6. When `Desk.ChangesAsync` reports a correction, the draft can still save an answer based on the original version and reopen the screen to see the correction. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W7. Showing a card through `Desk.ChangesAsync` leaves the desk's recorded inputs and token as they were. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W8. `Desk.ChangesAsync` delivers a correction written while the reader is still processing the first screen. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W9. Concurrent `Desk.ChangesAsync` watches on the same desk and on different desks independently receive the final cards after parallel writes. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W10. An active `Desk.ChangesAsync` watch keeps its desk alive. Once the watch ends the desk is collectible while the scope remains open. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W11. Canceling the caller's token ends `Desk.ChangesAsync` with `OperationCanceledException`. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W12. Canceling the scope ends `Desk.ChangesAsync` normally. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W13. Canceling the desk alone leaves its `Desk.ChangesAsync` watch running. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W14. `Desk.ChangesAsync` skips absent facts without calling a deferred loader or raising `Scope.Missing`. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W15. A stock write for one client causes no store reads by another client's `Desk.ChangesAsync` screen. A promotion written on their shared company floor wakes the screen. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W16. `Desk.ChangesAsync` delivers every accumulated message in append order even when several arrive between screen reads. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)

<a id="type-focusbatyr-desk-putasync-7b7aa6c5"></a>

#### PutAsync&lt;T&gt;

Records a decision using the value type's fact name.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type |
| --- | --- |
| value | T? |

**Returns:** Task&lt;Fact&lt;T&gt;&gt;

**Requirements**

- B1. `Desk.PutAsync` records in `Fact.BasedOn` the exact versions taken through individual `Desk.GetAsync` calls. An eligible fact the author did not take is absent from this record.
- B2. `Desk.PutAsync` records the facts taken through `Desk.GetAllAsync` and the named empty slots for facts missing from that read in `Fact.BasedOn`.
- B3. When `Desk.GetAsync` asks for a fact on the desk that remains absent, the next `Desk.PutAsync` records its named empty slot in `Fact.BasedOn`.
- B4. When an author reads a fact written with a `null` value, `Desk.PutAsync` records that fact's ID in `Fact.BasedOn`.
- C6. `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that desk remain available in history. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- P2. When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client floor, both messages are retained. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- P8. A write through a reopened `Scope` updates the shared input without canceling an existing desk or changing its earlier observations. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- L1. `Desk.PutAsync` saves a supervisor's remark with an allowed code and rejects a code outside the list by ordinal comparison. A refused write leaves the saved remark and store history unchanged.
- L2. When a supervisor writes a named remark through `Desk.PutAsync`, the desk can resolve its code list on demand. The decision records the exact list version in `Fact.BasedOn` even when the supervisor did not ask for it.
- L3. If the source list is outside the supervisor's desk, `Desk.PutAsync` throws `FocusException` naming the supervisor and source fact.
- L4. If a source list on the supervisor's desk is absent or has a null value, `Desk.PutAsync` throws `FocusException` naming the supervisor and source fact.
- L5. `Desk.PutAsync` can match a code against the named collection selected by `OneOfAttribute<TSource>.Collection`, using the single string property marked `[Key]` on each item.
- L6. `Desk.PutAsync` validates a limited code on a nested object, including when the object refers back to itself.
- L7. `Desk.PutAsync` validates limited decision properties on items inside a collection.
- L8. When a source has no collection, has several unnamed candidates, names an invalid collection, has an invalid item key, or supplies an empty list, `Desk.PutAsync` throws `FocusException` identifying the limited type and property.
- L9. `Desk.PutAsync` rejects a non-string property marked with `OneOfAttribute<TSource>` at write time and identifies its type and property.
- L10. `Desk.PutAsync` accepts a null limited string without reading the source list.
- L11. `Desk.PutAsync` does not walk the properties of an ordinary decision with no limits.
- D1. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a class-based fact on the floor declared by its class's `[LivesOn<TFloor>]` attribute. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D2. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a named fact on the floor declared by the `[LivesOn<TFloor>]` attribute on its `FactKey<T>` field. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D3. `Desk.PutAsync` keeps only the latest current fact for an undescribed fact on the writing desk's floor. The fact is visible to nobody on an automatically assembled desk. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- K4. `Desk.PutAsync` records `Desk.Who` as `Fact.Author` and records the time of the decision as `Fact.CreatedAt`. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K7. `Desk.PutAsync` gives a new decision a different `Fact.Id` even when its value equals the previous decision's value. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K10. `Desk.PutAsync` throws `FocusException` when `[LivesOn<TFloor>]` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K11. `Desk.PutAsync` throws `FocusException` when a description supplied through `Scope.Declare` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K16. `FactKey<T>`, `Fact<T>.Restore` and `Desk.PutAsync` require typed values. Untyped values, JSON elements, dictionaries and tuples are rejected, including inside arrays, lists and nullable wrappers. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- F8. `Scope.GetAsync` returns null for an absent floor type. `Desk.PutAsync` rejects an `IFloor` value with `FocusException` and saves nothing. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- S2. With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
- S3. When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.
- O11. `Desk.PutAsync` accepts an answer based on the notes already taken when another author appends a note on a farther floor. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O16. `Desk.PutAsync` leaves an observer of an accumulating input active without reading the archive. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)

<a id="type-focusbatyr-desk-putasync-b6768c0e"></a>

#### PutAsync&lt;T&gt;

Records a decision under an explicit fact key.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;T?&gt; |
| value | T? |

**Returns:** Task&lt;Fact&lt;T?&gt;&gt;

**Requirements**

- B1. `Desk.PutAsync` records in `Fact.BasedOn` the exact versions taken through individual `Desk.GetAsync` calls. An eligible fact the author did not take is absent from this record.
- B2. `Desk.PutAsync` records the facts taken through `Desk.GetAllAsync` and the named empty slots for facts missing from that read in `Fact.BasedOn`.
- B3. When `Desk.GetAsync` asks for a fact on the desk that remains absent, the next `Desk.PutAsync` records its named empty slot in `Fact.BasedOn`.
- B4. When an author reads a fact written with a `null` value, `Desk.PutAsync` records that fact's ID in `Fact.BasedOn`.
- C6. `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that desk remain available in history. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- P2. When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client floor, both messages are retained. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- P8. A write through a reopened `Scope` updates the shared input without canceling an existing desk or changing its earlier observations. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- L1. `Desk.PutAsync` saves a supervisor's remark with an allowed code and rejects a code outside the list by ordinal comparison. A refused write leaves the saved remark and store history unchanged.
- L2. When a supervisor writes a named remark through `Desk.PutAsync`, the desk can resolve its code list on demand. The decision records the exact list version in `Fact.BasedOn` even when the supervisor did not ask for it.
- L3. If the source list is outside the supervisor's desk, `Desk.PutAsync` throws `FocusException` naming the supervisor and source fact.
- L4. If a source list on the supervisor's desk is absent or has a null value, `Desk.PutAsync` throws `FocusException` naming the supervisor and source fact.
- L5. `Desk.PutAsync` can match a code against the named collection selected by `OneOfAttribute<TSource>.Collection`, using the single string property marked `[Key]` on each item.
- L6. `Desk.PutAsync` validates a limited code on a nested object, including when the object refers back to itself.
- L7. `Desk.PutAsync` validates limited decision properties on items inside a collection.
- L8. When a source has no collection, has several unnamed candidates, names an invalid collection, has an invalid item key, or supplies an empty list, `Desk.PutAsync` throws `FocusException` identifying the limited type and property.
- L9. `Desk.PutAsync` rejects a non-string property marked with `OneOfAttribute<TSource>` at write time and identifies its type and property.
- L10. `Desk.PutAsync` accepts a null limited string without reading the source list.
- L11. `Desk.PutAsync` does not walk the properties of an ordinary decision with no limits.
- D1. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a class-based fact on the floor declared by its class's `[LivesOn<TFloor>]` attribute. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D2. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a named fact on the floor declared by the `[LivesOn<TFloor>]` attribute on its `FactKey<T>` field. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D3. `Desk.PutAsync` keeps only the latest current fact for an undescribed fact on the writing desk's floor. The fact is visible to nobody on an automatically assembled desk. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- K4. `Desk.PutAsync` records `Desk.Who` as `Fact.Author` and records the time of the decision as `Fact.CreatedAt`. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K7. `Desk.PutAsync` gives a new decision a different `Fact.Id` even when its value equals the previous decision's value. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K10. `Desk.PutAsync` throws `FocusException` when `[LivesOn<TFloor>]` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K11. `Desk.PutAsync` throws `FocusException` when a description supplied through `Scope.Declare` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K16. `FactKey<T>`, `Fact<T>.Restore` and `Desk.PutAsync` require typed values. Untyped values, JSON elements, dictionaries and tuples are rejected, including inside arrays, lists and nullable wrappers. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- F8. `Scope.GetAsync` returns null for an absent floor type. `Desk.PutAsync` rejects an `IFloor` value with `FocusException` and saves nothing. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- S2. With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
- S3. When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.
- O11. `Desk.PutAsync` accepts an answer based on the notes already taken when another author appends a note on a farther floor. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)
- O16. `Desk.PutAsync` leaves an observer of an accumulating input active without reading the archive. — [Source](../../tests/FocusBatyr.Tests/UnseenRequirements.cs)

<a id="type-focusbatyr-desk-id"></a>

#### Id

Identifies this desk for its lifetime. Each new desk gets a new ID.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Returns:** Guid

**Requirements**

- K14. Each call to `Scope.Desk` gives `Desk.Id` a new `Guid`, even for the same specialist. — [Source](../../tests/FocusBatyr.Tests/DeskIdentityRequirements.cs)
- K15. `Desk.Id` stays the same for the lifetime of the desk. — [Source](../../tests/FocusBatyr.Tests/DeskIdentityRequirements.cs)

<a id="type-focusbatyr-desk-who"></a>

#### Who

Gets the specialist's name.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Returns:** string

<a id="type-focusbatyr-desk-token"></a>

#### Token

Gets the token canceled when this desk or its scope is canceled.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Returns:** CancellationToken

**Requirements**

- C1. `Desk.Token` stays active when another author replaces a direct input. The desk can write using the version it took. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- C2. `Desk.Token` stays active when another author fills a recorded empty slot. The desk can still write using that empty slot. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- C3. `Desk.Token` stays active when the desk's own specialist writes a decision that changes an input the desk took. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- P5. A write through `Desk.PutAsync` on one client leaves `Desk.Token` active on a desk that took an input with the same name on a sibling client. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)

<a id="type-focusbatyr-desk-taken"></a>

#### Taken

Gets the distinct versions and empty slots taken so far, in order of first use.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Returns:** IReadOnlyList&lt;[FactRef](shared.md#type-focusbatyr-factref)&gt;

**Requirements**

- B6. `Desk.Taken` lists the versions taken by this desk in order. Repeated reads of one version do not duplicate it, and later reads leave earlier decisions unchanged.

<a id="type-focusbatyr-desk-written"></a>

#### Written

Gets the decisions successfully written by this desk so far.

[Source](../../src/FocusBatyr/Desk.Cards.cs)

**Returns:** IReadOnlyList&lt;Fact&gt;

**Requirements**

- B7. `Desk.Written` retains each successful decision in order even if the specialist subsequently throws. Another desk for the same specialist starts empty.
