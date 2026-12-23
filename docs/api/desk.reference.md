# Desk reference

[Library API](index.md) · [Overview](desk.md)

## Operations

<a id="type-focusbatyr-desk"></a>

### Desk

[Source](../../src/FocusBatyr/Desk.cs)

A specialist's list of available facts and the inputs the specialist took.

<a id="type-focusbatyr-desk-cancel"></a>

#### Cancel

Cancels this desk.

[Source](../../src/FocusBatyr/Desk.cs)

**Requirements**

- C5. `Desk.Cancel` cancels only that desk's `Token`. Its scope and other desks stay active. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)

<a id="type-focusbatyr-desk-getasync"></a>

#### GetAsync&lt;T&gt;

Reads one fact on the desk and records it as an input.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| key | FactKey&lt;T&gt;? | The named fact key, when reading by name. |

**Returns:** Task&lt;Fact&lt;T&gt;?&gt;

The current fact or null if it is absent.

**Requirements**

- P6. Canceling a desk waiting on a store read through `Desk.GetAsync` leaves another desk able to finish reading the same fact. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- V4. `Desk.GetAsync` throws `FocusException` for a request outside the desk's fact list.
- K2. `Desk.GetAsync` reads two class-based facts independently when their distinct types wrap values of the same type. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K3. `Desk.GetAsync` reads named facts by their `FactKey<T>`. Two keys with different names can identify separate facts of the same value type. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- M1. On an allowed request for an absent fact, `Desk.GetAsync` awaits `IFactResolver.ResolveAsync` with the request's scope and key, then returns the fact if it was written. It does not raise `Scope.Missing` in that case. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M2. If the fact remains absent after `IFactResolver.ResolveAsync` completes, `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key, then returns `null`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M3. With no resolver registered, an allowed request for an absent fact through `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key and returns `null`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M4. `Desk.GetAsync` returns an existing fact with a `null` value without calling `IFactResolver.ResolveAsync` or raising `Scope.Missing`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M7. `Desk.GetAsync` raises `Scope.Missing` on the requesting desk's scope and on every ancestor scope when the requested fact remains absent. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- M8. An exception thrown by `IFactResolver.ResolveAsync` propagates out of `Desk.GetAsync` unchanged. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- S12. `Desk.GetAsync` issues name queries only for the requested fact, even if the floor holds many messages.

<a id="type-focusbatyr-desk-getallasync"></a>

#### GetAllAsync

Reads visible values in desk order and records the facts taken in the same order.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** Task&lt;IReadOnlyList&lt;Fact&gt;&gt;

The taken facts that have non-null values.

**Requirements**

- V7. `Desk.GetAllAsync` returns facts in ordinal name order on an automatic desk and in the supplied name order on an explicit desk. Decisions of one accumulating name keep their write order within a floor, and `Fact.BasedOn` retains the same order.
- V5. `Desk.GetAllAsync` returns the available facts on the desk in one read, including all current decisions for a visible accumulating fact.
- V6. `Desk.GetAllAsync` leaves out facts whose value is `null`. The next `Desk.PutAsync` records those facts as taken in `Fact.BasedOn`.
- M5. `Desk.GetAllAsync` leaves absent facts out of its result without calling `IFactResolver.ResolveAsync` or raising `Scope.Missing`. — [Source](../../tests/FocusBatyr.Tests/MissingRequirements.cs)
- S13. `Desk.GetAllAsync` issues name queries only for the names visible on the desk.

<a id="type-focusbatyr-desk-changesasync"></a>

#### ChangesAsync

Streams the cards not yet taken and follows their changes within this process.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| ct | CancellationToken | A token that ends the stream with System.OperationCanceledException. |

**Returns:** IAsyncEnumerable&lt;Fact&gt;

The cards in desk order on each read, including withdrawals of known cards.

**Remarks**

The watch survives desk cancellation. Canceling its scope ends the stream normally.

**Requirements**

- W1. `Desk.ChangesAsync` first returns the current cards on a fresh desk in desk order. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W2. `Desk.ChangesAsync` first returns the current cards the specialist has yet to take. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W3. `Desk.ChangesAsync` follows a changed card, a newly available card, and a withdrawal of a card it has shown. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W4. `Desk.ChangesAsync` returns the specialist's own cards both at the start and after a new write. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W5. `Desk.ChangesAsync` returns a withdrawal once for a card already taken or shown. Null items of accumulating facts and withdrawals of unknown cards are omitted. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W6. When `Desk.ChangesAsync` reports a change to a draft's inputs, the draft's late write is still refused. The canceled draft can start another watch. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W7. Showing a card through `Desk.ChangesAsync` leaves the desk's recorded inputs and token as they were. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W8. `Desk.ChangesAsync` delivers the latest value when a write lands during an earlier read of that card. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W9. Concurrent `Desk.ChangesAsync` watches on the same desk and on different desks independently receive the final cards after parallel writes. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W10. An active `Desk.ChangesAsync` watch keeps its desk and scope alive through garbage collection, and they are collectible after the watch ends. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W11. Canceling the caller's token ends `Desk.ChangesAsync` with `OperationCanceledException`. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W12. Canceling the scope ends `Desk.ChangesAsync` normally. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W13. Canceling the desk alone leaves its `Desk.ChangesAsync` watch running. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W14. `Desk.ChangesAsync` leaves absent cards out without calling the resolver or raising `Missing`. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)
- W15. A stock write for one client causes no store reads by another client's `Desk.ChangesAsync` screen. A promotion written on their shared company floor wakes the screen. — [Source](../../tests/FocusBatyr.Tests/DeskChangeRequirements.cs)

<a id="type-focusbatyr-desk-putasync-7b7aa6c5"></a>

#### PutAsync&lt;T&gt;

Records a decision using the value type's fact name.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| value | T? | The decision value, including null to record an empty decision. |

**Returns:** Task&lt;Fact&lt;T&gt;&gt;

The new fact.

**Requirements**

- B1. `Desk.PutAsync` records in `Fact.BasedOn` the exact versions taken through individual `Desk.GetAsync` calls. An eligible fact the author did not take is absent from this record.
- B2. `Desk.PutAsync` records the facts taken through `Desk.GetAllAsync` and the named empty slots for facts missing from that read in `Fact.BasedOn`.
- B3. When `Desk.GetAsync` asks for a fact on the desk that remains absent, the next `Desk.PutAsync` records its named empty slot in `Fact.BasedOn`.
- B4. When an author reads a fact written with a `null` value, `Desk.PutAsync` records that fact's ID in `Fact.BasedOn`.
- C6. `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that desk remain available in history. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- P2. When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client floor, both messages are retained. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- P8. `Desk.PutAsync` cancels a live desk that observed the replaced input, even when the writer opened a scope at the same address in a separate `Scope.Open` call. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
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
- F8. `Scope.GetAsync` returns null for an absent floor type. `Desk.PutAsync` rejects an `IFloor` value with `FocusException` and saves nothing. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- S2. With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
- S3. When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.
- O11. `Desk.PutAsync` on a still-open desk is rejected after an unseen item is added to an observed accumulating input on a farther floor.
- O16. A write through `Desk.PutAsync` cancels a desk with an unseen accumulating input without reading the input's full history when the latest record proves the change.

<a id="type-focusbatyr-desk-putasync-b6768c0e"></a>

#### PutAsync&lt;T&gt;

Records a decision under an explicit fact key.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| key | FactKey&lt;T?&gt; | The fact key. |
| value | T? | The decision value, including null to record an empty decision. |

**Returns:** Task&lt;Fact&lt;T?&gt;&gt;

The new fact.

**Requirements**

- B1. `Desk.PutAsync` records in `Fact.BasedOn` the exact versions taken through individual `Desk.GetAsync` calls. An eligible fact the author did not take is absent from this record.
- B2. `Desk.PutAsync` records the facts taken through `Desk.GetAllAsync` and the named empty slots for facts missing from that read in `Fact.BasedOn`.
- B3. When `Desk.GetAsync` asks for a fact on the desk that remains absent, the next `Desk.PutAsync` records its named empty slot in `Fact.BasedOn`.
- B4. When an author reads a fact written with a `null` value, `Desk.PutAsync` records that fact's ID in `Fact.BasedOn`.
- C6. `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that desk remain available in history. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- P2. When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client floor, both messages are retained. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
- P8. `Desk.PutAsync` cancels a live desk that observed the replaced input, even when the writer opened a scope at the same address in a separate `Scope.Open` call. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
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
- F8. `Scope.GetAsync` returns null for an absent floor type. `Desk.PutAsync` rejects an `IFloor` value with `FocusException` and saves nothing. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)
- S2. With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
- S3. When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.
- O11. `Desk.PutAsync` on a still-open desk is rejected after an unseen item is added to an observed accumulating input on a farther floor.
- O16. A write through `Desk.PutAsync` cancels a desk with an unseen accumulating input without reading the input's full history when the latest record proves the change.

<a id="type-focusbatyr-desk-id"></a>

#### Id

Identifies this desk for its lifetime. Each new desk gets a new ID.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** Guid

**Requirements**

- K14. Each call to `Scope.Desk` gives `Desk.Id` a new `Guid`, even for the same specialist. — [Source](../../tests/FocusBatyr.Tests/DeskIdentityRequirements.cs)
- K15. `Desk.Id` stays the same for the lifetime of the desk. — [Source](../../tests/FocusBatyr.Tests/DeskIdentityRequirements.cs)

<a id="type-focusbatyr-desk-who"></a>

#### Who

Gets the specialist's name.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** string

<a id="type-focusbatyr-desk-token"></a>

#### Token

Gets the token canceled when this desk or its scope is canceled, or another specialist changes a taken input.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** CancellationToken

**Requirements**

- C1. `Desk.Token` is canceled when another author replaces a direct input already taken at that desk. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- C2. `Desk.Token` is canceled when another author writes a fact for an empty slot already recorded at that desk. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- C3. `Desk.Token` stays active when the desk's own specialist writes a decision that changes an input the desk took. — [Source](../../tests/FocusBatyr.Tests/CancellationRequirements.cs)
- P5. A write through `Desk.PutAsync` on one client leaves `Desk.Token` active on a desk that took an input with the same name on a sibling client. — [Source](../../tests/FocusBatyr.Tests/ConcurrencyRequirements.cs)
