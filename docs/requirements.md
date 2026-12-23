# Requirements (0.3)

Each requirement is one test. The test's `<summary>` is the requirement's ID and text, word for word. Use `[Requirement<T>(nameof(T.Member))]` to link it to the public member. Adding or changing a requirement requires the owner's approval.

Words used below

- **Floor** means a level of the scope hierarchy. An `IFloor` supplies its key, and `IFloor<TParent>` declares the parent type.
- **Scope** means an opened floor at a `ScopeAddress`. The root `Scope` comes from dependency injection.
- **Desk** means a specialist's access to a scope. It records the specialist's identity and what the specialist read.
- **Fact** means one recorded decision in a `Fact<T>`. Its value may be `null`.
- **Fact key** means the name and value type in a `FactKey<T>`. A fact can also be addressed by its value type.
- **Description** means a fact's home floor, whether it accumulates, and who can see it.
- **Empty slot** means a named input that was absent when the desk read it.

## F. Floors and scope reads

<!-- ticket 2 -->

- **F1.** `Scope.Open` opens a root floor under the root scope and an `IFloor<TParent>` under its declared parent.
- **F2.** `Scope.Open` throws `FocusException` when asked to open a child floor under a different parent type.
- **F4.** `Scope.GetAsync` reads a fact on the current floor or an ancestor floor. An ancestor or a sibling cannot read a fact written only on the current floor.
- **F5.** After reopening a floor with `Scope.Open` using the same floor type and key under the same parent, a read through the reopened scope returns the fact written through the original scope.
- **F6.** `ScopeAddress.Floors` lists the short floor names and keys from the top floor down. `ScopeAddress.ToString` gives the canonical address using those names and keys.
- **F7.** `AddFocusBatyr` rejects floor types with duplicate short names so that their `Scope.Open` addresses are unambiguous.
- **F8.** `Scope.GetAsync` returns null for an absent floor type. `Desk.PutAsync` rejects an `IFloor` value with `FocusException` and saves nothing.

## D. Fact descriptions

<!-- ticket 2 -->

- **D1.** After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a class-based fact on the floor declared by its class's `[LivesOn<TFloor>]` attribute.
- **D2.** After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a named fact on the floor declared by the `[LivesOn<TFloor>]` attribute on its `FactKey<T>` field.
- **D3.** `Desk.PutAsync` keeps only the latest current fact for an undescribed fact on the writing desk's floor. The fact is visible to nobody on an automatically assembled desk.
- **D4.** `Scope.Declare` applies the nearest description's supplied settings and takes omitted settings from the descriptions above it, including attributes discovered at registration.
- **D5.** `Scope.Declare` can describe a new named fact with no attributed declaration, so a desk can write it by key and read it according to that description.
- **D6.** `Scope.Declare` throws `FocusException` on a second description of the same fact on the same floor.
- **D7.** With two attributed descriptions of the same fact in the assemblies supplied to `AddFocusBatyr`, resolving the root `Scope` throws `FocusException` under the same duplicate-description rule as `Scope.Declare`.
- **D8.** Sibling turns can each use `Scope.Declare` to set different descriptions for the same fact. Declaring settings on a subsequent turn leaves the first turn's settings in effect on that turn.
- **D9.** `Scope.Accumulates` returns `true` for a fact type marked with `[Accumulates]`.
- **D10.** `Scope.Accumulates` returns `true` for a named fact whose `FactKey<T>` field is marked with `[Accumulates]`.
- **D11.** `Scope.Accumulates` returns `true` for a fact declared with `many: true` on the current floor.
- **D12.** `Scope.Accumulates` inherits the setting from a floor above when the local description omits `many`.
- **D13.** `Scope.Accumulates` returns `false` when a local `many: false` overrides an inherited `true` setting.
- **D14.** `Scope.Accumulates` returns `false` for an undescribed fact.

## K. Fact identity and writes

<!-- ticket 2 -->

- **K1.** A `FactKey<T>` field initialized without an explicit name exposes the field name through `FactKey.Name` and the value type `T` through `FactKey.Type`.
- **K2.** `Desk.GetAsync` reads two class-based facts independently when their distinct types wrap values of the same type.
- **K3.** `Desk.GetAsync` reads named facts by their `FactKey<T>`. Two keys with different names can identify separate facts of the same value type.
- **K4.** `Desk.PutAsync` records `Desk.Who` as `Fact.Author` and records the time of the decision as `Fact.CreatedAt`.
- **K5.** `Scope.GetAllAsync` returns every decision written for an `[Accumulates]` fact in the current scope's floor chain.
- **K6.** `Scope.FindAsync` returns a superseded fact by its original `Fact.Id` after `Desk.PutAsync` replaces the current fact.
- **K7.** `Desk.PutAsync` gives a new decision a different `Fact.Id` even when its value equals the previous decision's value.
- **K8.** `Scope.GetAsync` returns `null` for an absent fact and returns a fact with a `null` value after `Desk.PutAsync` explicitly writes that value.
- **K9.** `Scope.Declare` can change the home floor for a subsequent write. A previously written fact stays on its original floor.
- **K10.** `Desk.PutAsync` throws `FocusException` when `[LivesOn<TFloor>]` assigns a fact's home above an `[Isolated]` floor that contains the desk.
- **K11.** `Desk.PutAsync` throws `FocusException` when a description supplied through `Scope.Declare` assigns a fact's home above an `[Isolated]` floor that contains the desk.
- **K12.** `Scope.GetAsync` and `Desk.GetAsync` return the latest decision for an accumulating fact.
- **K13.** `Scope.GetAllAsync` and `Desk.GetAllAsync` return the decisions for an accumulating fact in write order on each floor, starting with the farthest floor.
- **K14.** Each call to `Scope.Desk` gives `Desk.Id` a new `Guid`, even for the same specialist.
- **K15.** `Desk.Id` stays the same for the lifetime of the desk.

## V. Desk visibility and reads

<!-- ticket 2 -->

- **V1.** `Scope.Desk` uses `[SeenBy]` to expose a fact to the listed specialists. A fact without a visibility setting is absent from automatically assembled desks.
- **V2.** `Scope.Desk` exposes a fact marked `[SeenBy(SeenByAttribute.Everyone)]` to any specialist.
- **V3.** `Scope.Desk` with an explicit fact list uses that list in place of automatic visibility. The list can include both class-based facts and named facts.
- **V4.** `Desk.GetAsync` throws `FocusException` for a request outside the desk's fact list.
- **V5.** `Desk.GetAllAsync` returns the available facts on the desk in one read, including all current decisions for a visible accumulating fact.
- **V6.** `Desk.GetAllAsync` leaves out facts whose value is `null`. The next `Desk.PutAsync` records those facts as taken in `Fact.BasedOn`.
- **V7.** `Desk.GetAllAsync` returns facts in ordinal name order on an automatic desk and in the supplied name order on an explicit desk. Decisions of one accumulating name keep their write order within a floor, and `Fact.BasedOn` retains the same order.

## B. What the author read

<!-- ticket 3 -->

- **B1.** `Desk.PutAsync` records in `Fact.BasedOn` the exact versions taken through individual `Desk.GetAsync` calls. An eligible fact the author did not take is absent from this record.
- **B2.** `Desk.PutAsync` records the facts taken through `Desk.GetAllAsync` and the named empty slots for facts missing from that read in `Fact.BasedOn`.
- **B3.** When `Desk.GetAsync` asks for a fact on the desk that remains absent, the next `Desk.PutAsync` records its named empty slot in `Fact.BasedOn`.
- **B4.** When an author reads a fact written with a `null` value, `Desk.PutAsync` records that fact's ID in `Fact.BasedOn`.
- **B5.** `Fact.BasedOn` retains each original input's ID, name, value, and author after replacement. Each input's own `BasedOn` is empty.

## O. One-step staleness

<!-- ticket 3 -->

Flow refreshes each specialist's derived inputs before checking that specialist's decision, working through the chain one step at a time. Each call checks the original author's direct inputs.

- **O1.** `Scope.IsOutdatedAsync` reports a decision as outdated when another author supplies a fact for a direct input recorded as an empty slot.
- **O2.** `Scope.IsOutdatedAsync` reports a decision as outdated when another author replaces a direct input with a new decision, even if its value is equal.
- **O3.** `Scope.IsOutdatedAsync` keeps a decision current when only an input of one of its direct inputs has changed. It reports the decision as outdated once that direct input is replaced.
- **O4.** `Scope.IsOutdatedAsync` ignores a replacement of a direct input when the replacing fact's author is the decision's own author.
- **O5.** `Scope.UnseenAsync` returns the replacement of a single current input with its own direct inputs restored.
- **O6.** `Scope.UnseenAsync` returns a fact from another author that fills a recorded empty slot.
- **O7.** `Scope.UnseenAsync` returns the current null-valued fact when another author withdraws a direct input.
- **O8.** `Scope.UnseenAsync` returns an empty list for a current decision, and `Scope.IsOutdatedAsync` returns false for it.
- **O9.** `Scope.IsOutdatedAsync` reports an answer as outdated when an unseen buyer message precedes a newer message written by the answer's own author.
- **O10.** `Scope.IsOutdatedAsync` reports an answer as outdated when an accumulating input gains an unseen item on a farther floor while the nearer floor's latest item stays the same.
- **O11.** `Desk.PutAsync` on a still-open desk is rejected after an unseen item is added to an observed accumulating input on a farther floor.
- **O12.** After `Desk.GetAsync` takes only the latest item of an accumulating input, `Scope.UnseenAsync` excludes the earlier items on its floor and returns new items from other authors.
- **O13.** `Scope.UnseenAsync` returns the same ordered facts for a decision restored from a shared store through a fresh root.
- **O14.** For an accumulating input on a floor the author did not take from, `Scope.UnseenAsync` includes all otherwise unseen items nearer than the nearest taken floor and only items created after the earliest taken item on farther floors.
- **O15.** On a floor with a taken item, `Scope.UnseenAsync` uses append order even when an unseen item was created before the taken item.
- **O16.** A write through `Desk.PutAsync` cancels a desk with an unseen accumulating input without reading the input's full history when the latest record proves the change.

## C. Cancellation

<!-- ticket 3 -->

- **C1.** `Desk.Token` is canceled when another author replaces a direct input already taken at that desk.
- **C2.** `Desk.Token` is canceled when another author writes a fact for an empty slot already recorded at that desk.
- **C3.** `Desk.Token` stays active when the desk's own specialist writes a decision that changes an input the desk took.
- **C4.** `Scope.Cancel` cancels the scope's `Token`, its descendant scope tokens, and the desk tokens on those scopes. Ancestor and sibling scope tokens stay active.
- **C5.** `Desk.Cancel` cancels only that desk's `Token`. Its scope and other desks stay active.
- **C6.** `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that desk remain available in history.

## M. Missing facts

<!-- ticket 4 -->

- **M1.** On an allowed request for an absent fact, `Desk.GetAsync` awaits `IFactResolver.ResolveAsync` with the request's scope and key, then returns the fact if it was written. It does not raise `Scope.Missing` in that case.
- **M2.** If the fact remains absent after `IFactResolver.ResolveAsync` completes, `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key, then returns `null`.
- **M3.** With no resolver registered, an allowed request for an absent fact through `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key and returns `null`.
- **M4.** `Desk.GetAsync` returns an existing fact with a `null` value without calling `IFactResolver.ResolveAsync` or raising `Scope.Missing`.
- **M5.** `Desk.GetAllAsync` leaves absent facts out of its result without calling `IFactResolver.ResolveAsync` or raising `Scope.Missing`.
- **M6.** An absent fact read through `Scope.GetAsync` returns `null` without calling `IFactResolver.ResolveAsync` or raising `Scope.Missing`.
- **M7.** `Desk.GetAsync` raises `Scope.Missing` on the requesting desk's scope and on every ancestor scope when the requested fact remains absent.
- **M8.** An exception thrown by `IFactResolver.ResolveAsync` propagates out of `Desk.GetAsync` unchanged.

## S. Fact storage

<!-- ticket 4 -->

- **S1.** With no registered `IFactStore`, a scope resolved after `AddFocusBatyr` serves facts written in the running process through `Scope.GetAsync`.
- **S2.** With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
- **S3.** When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.
- **S4.** `Scope.Open` performs no store I/O. `Scope.GetAsync` asks `IFactStore.LatestAsync` for the requested name at the opened `ScopeAddress`.
- **S5.** After a fresh root scope opens the same `ScopeAddress` in the same store, `Scope.GetAsync` restores the stored fact's ID, name, value, author, creation time, and references to its original inputs by ID and name.
- **S6.** `Scope.FindAsync` uses `IFactStore.FindAsync` to recover a historical fact by ID without opening its original floor.
- **S7.** After reopening the same `ScopeAddress` from persistent storage, `Scope.IsOutdatedAsync` still reports a decision as outdated when a previously empty input now has a fact. The saved `StoredFact.BasedOn` preserves that empty slot alongside references to actual facts.
- **S8.** After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` creates a new desk for the same specialist with no reads inherited from the previous desk.
- **S9.** After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Token` starts active even if the previous process canceled that floor.
- **S10.** After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` uses the descriptions in the fresh scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take effect.
- **S11.** Two roots sharing one store read each other's completed writes through `Scope.GetAsync` on the same `ScopeAddress`, even when both scopes are already open.
- **S12.** `Desk.GetAsync` issues name queries only for the requested fact, even if the floor holds many messages.
- **S13.** `Desk.GetAllAsync` issues name queries only for the names visible on the desk.

## P. Concurrent floors and desks

<!-- ticket 6 -->

Flow serializes writes within a turn. Different turns and clients can run concurrently in the same process, and the application's store can receive overlapping calls. Reads see saved decisions in the store's append order.

- **P1.** When 64 clients under one company each run 30 turns in parallel, every client can read all 30 of its accumulating messages through `Scope.GetAllAsync` and each turn can read its own answer through `Scope.GetAsync`.
- **P2.** When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client floor, both messages are retained.
- **P3.** Calls to `Scope.Open` for the same address return the same scope object while it is reachable, including concurrent opens.
- **P5.** A write through `Desk.PutAsync` on one client leaves `Desk.Token` active on a desk that took an input with the same name on a sibling client.
- **P6.** Canceling a desk waiting on a store read through `Desk.GetAsync` leaves another desk able to finish reading the same fact.
- **P8.** `Desk.PutAsync` cancels a live desk that observed the replaced input, even when the writer opened a scope at the same address in a separate `Scope.Open` call.
- **P9.** After 10,000 clients each open a turn with `Scope.Open`, write, and are dropped, the client scopes, turn scopes, and desks are collectible while the company remains reachable.
- **P10.** A `Scope.Desk` that has taken an input is collectible after its caller drops it, even if its scope is still reachable and the desk was never canceled.

## T. Specialists

<!-- ticket 8 -->

- **T1.** An `ISpecialist.DecideAsync` given only its desk can put several decisions. Each records `Desk.Who` as the author and the inputs the specialist took.

## L. Decisions limited to a list

<!-- ticket 9 -->

- **L1.** `Desk.PutAsync` saves a supervisor's remark with an allowed code and rejects a code outside the list by ordinal comparison. A refused write leaves the saved remark and store history unchanged.
- **L2.** When a supervisor writes a named remark through `Desk.PutAsync`, the desk can resolve its code list on demand. The decision records the exact list version in `Fact.BasedOn` even when the supervisor did not ask for it.
- **L3.** If the source list is outside the supervisor's desk, `Desk.PutAsync` throws `FocusException` naming the supervisor and source fact.
- **L4.** If a source list on the supervisor's desk is absent or has a null value, `Desk.PutAsync` throws `FocusException` naming the supervisor and source fact.
- **L5.** `Desk.PutAsync` can match a code against the named collection selected by `OneOfAttribute<TSource>.Collection`, using the single string property marked `[Key]` on each item.
- **L6.** `Desk.PutAsync` validates a limited code on a nested object, including when the object refers back to itself.
- **L7.** `Desk.PutAsync` validates limited decision properties on items inside a collection.
- **L8.** When a source has no collection, has several unnamed candidates, names an invalid collection, has an invalid item key, or supplies an empty list, `Desk.PutAsync` throws `FocusException` identifying the limited type and property.
- **L9.** `Desk.PutAsync` rejects a non-string property marked with `OneOfAttribute<TSource>` at write time and identifies its type and property.
- **L10.** `Desk.PutAsync` accepts a null limited string without reading the source list.
- **L11.** `Desk.PutAsync` does not walk the properties of an ordinary decision with no limits.

## W. Watching a desk

<!-- ticket 11 -->

- **W1.** `Desk.ChangesAsync` first returns the current cards on a fresh desk in desk order.
- **W2.** `Desk.ChangesAsync` first returns the current cards the specialist has yet to take.
- **W3.** `Desk.ChangesAsync` follows a changed card, a newly available card, and a withdrawal of a card it has shown.
- **W4.** `Desk.ChangesAsync` returns the specialist's own cards both at the start and after a new write.
- **W5.** `Desk.ChangesAsync` returns a withdrawal once for a card already taken or shown. Null items of accumulating facts and withdrawals of unknown cards are omitted.
- **W6.** When `Desk.ChangesAsync` reports a change to a draft's inputs, the draft's late write is still refused. The canceled draft can start another watch.
- **W7.** Showing a card through `Desk.ChangesAsync` leaves the desk's recorded inputs and token as they were.
- **W8.** `Desk.ChangesAsync` delivers the latest value when a write lands during an earlier read of that card.
- **W9.** Concurrent `Desk.ChangesAsync` watches on the same desk and on different desks independently receive the final cards after parallel writes.
- **W10.** An active `Desk.ChangesAsync` watch keeps its desk and scope alive through garbage collection, and they are collectible after the watch ends.
- **W11.** Canceling the caller's token ends `Desk.ChangesAsync` with `OperationCanceledException`.
- **W12.** Canceling the scope ends `Desk.ChangesAsync` normally.
- **W13.** Canceling the desk alone leaves its `Desk.ChangesAsync` watch running.
- **W14.** `Desk.ChangesAsync` leaves absent cards out without calling the resolver or raising `Missing`.

<!-- ticket 12 -->

- **W15.** A stock write for one client causes no store reads by another client's `Desk.ChangesAsync` screen. A promotion written on their shared company floor wakes the screen.
