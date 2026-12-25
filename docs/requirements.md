# Requirements

Each requirement is one test. The test's `<summary>` is the requirement's ID and text, word for word. Use `[Requirement<T>(nameof(T.Member))]` to link it to the public member. Adding or changing a requirement requires the owner's approval.

Words used below

- **Floor** means a level of the scope hierarchy. An `IFloor` supplies its key, and `IFloor<TParent>` declares the parent type.
- **Scope** means an opened floor at a `ScopeAddress`. Each dependency injection scope provides an independent root and working memory for one run.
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
- **K16.** `FactKey<T>`, `Fact<T>.Restore` and `Desk.PutAsync` require typed values. Untyped values, JSON elements, dictionaries and tuples are rejected, including inside arrays, lists and nullable wrappers.
- **K17.** A name already used for a string fact cannot be read or written with an incompatible type in the same scope.
- **K18.** Only `Fact<T>` exposes the typed value. `Fact` exposes metadata and direct references without a public constructor.
- **K19.** `Fact<T>.Restore` rejects an empty version ID, blank names, unnamed references and self-references. A named empty input is valid. `FactKey<T>` rejects blank names.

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
- **B5.** `Fact.BasedOn` retains only the original ID and name of each direct input after replacement. Earlier inputs remain on the original fact.
- **B6.** `Desk.Taken` lists the versions taken by this desk in order. Repeated reads of one version do not duplicate it, and later reads leave earlier decisions unchanged.
- **B7.** `Desk.Written` retains each successful decision in order even if the specialist subsequently throws. Another desk for the same specialist starts empty.

## O. One-step staleness

<!-- ticket 3 -->

These diagnostic reads compare direct inputs in working memory. They neither consult the archive nor schedule work.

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
- **O11.** `Desk.PutAsync` accepts an answer based on the notes already taken when another author appends a note on a farther floor.
- **O12.** After `Desk.GetAsync` takes only the latest item of an accumulating input, `Scope.UnseenAsync` excludes the earlier items on its floor and returns new items from other authors.
- **O13.** `Scope.UnseenAsync` returns the same ordered changes after explicit import of the decision and its input history in a fresh run.
- **O14.** For an accumulating input on a floor the author did not take from, `Scope.UnseenAsync` includes all otherwise unseen items nearer than the nearest taken floor and only items created after the earliest taken item on farther floors.
- **O15.** On a floor with a taken item, `Scope.UnseenAsync` uses append order even when an unseen item was created before the taken item.
- **O16.** `Desk.PutAsync` leaves an observer of an accumulating input active without reading the archive.
- **O17.** `Scope.UnseenAsync` and `Scope.IsOutdatedAsync` do not infer a change from an unavailable input or read the archive to reconstruct it.

## C. Cancellation

<!-- ticket 3 -->

- **C1.** `Desk.Token` stays active when another author replaces a direct input. The desk can write using the version it took.
- **C2.** `Desk.Token` stays active when another author fills a recorded empty slot. The desk can still write using that empty slot.
- **C3.** `Desk.Token` stays active when the desk's own specialist writes a decision that changes an input the desk took.
- **C4.** `Scope.Cancel` cancels the scope's `Token`, its descendant scope tokens, and the desk tokens on those scopes. Ancestor and sibling scope tokens stay active.
- **C5.** `Desk.Cancel` cancels only that desk's `Token`. Its scope and other desks stay active.
- **C6.** `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that desk remain available in history.

## M. Missing facts and deferred imports

<!-- ticket 4 -->

- **M1.** `Desk.GetAsync` waits for the requested key's deferred import, takes its original version without saving it, and raises no `Scope.Missing` event.
- **M2.** After a deferred import returns `null`, `Desk.GetAsync` reports `Scope.Missing` for the requesting desk and key. Further requests reuse the confirmed absence.
- **M3.** Without a deferred import, an allowed request for an absent fact through `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key and returns `null`.
- **M4.** `Desk.GetAsync` returns an existing withdrawal without calling the loader or raising `Scope.Missing`.
- **M5.** `Desk.GetAllAsync` omits absent facts without calling loaders or raising `Scope.Missing`.
- **M6.** `Scope.GetAsync` and `Scope.GetAllAsync` use memory alone and raise no `Scope.Missing` event.
- **M7.** `Desk.GetAsync` raises `Scope.Missing` on the requesting desk's scope and on every ancestor scope when the requested fact remains absent.
- **M8.** `Desk.GetAsync` propagates a loader failure unchanged without reporting absence or retrying automatically. A later explicit request can retry.
- **M9.** `Desk.GetAsync` checks access before loading and rejects a returned version with a different name.
- **M10.** A version written during a deferred import takes precedence over the late result, including when the write is a withdrawal.
- **M11.** Deferred imports are shared by desks on the same floor and remain independent across clients and service scopes.
- **M12.** Canceling the floor cancels the deferred import and its waiting `Desk.GetAsync` request.

- **M13.** A deferred client price hides the company price until an explicit read resolves the nearer source. A preview records neither the company price nor an empty slot.
- **M14.** A missing client price reveals the company price on the same request. The desk takes only the returned version.
- **M15.** Canceling a second reader stops its wait even while the shared loader is executing synchronous work.

## I. Imported versions

- **I1.** `Scope.Import` preserves append order for accumulating facts, ignores identical versions and rejects conflicting data for the same ID.
- **I2.** `Scope.Import` checks the declared home floor for both supplied versions and deferred imports.
- **I3.** Opening the first `Desk` closes both forms of `Scope.Import` across the run, including on newly opened floors. Registered loaders remain available.

## S. Fact storage

<!-- ticket 4 -->

- **S1.** Without an `IFactStore`, `Scope.GetAsync` serves facts written in the same run.
- **S2.** With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
- **S3.** When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.
- **S4.** `Scope.Open`, `Scope.GetAsync`, `Scope.GetAllAsync` and `Scope.FindAsync` perform no archive I/O, even for facts saved at the same address in a previous run.
- **S5.** `Fact<T>.Restore` and `Scope.Import` preserve the ID, name, value, author, timestamp and ordered direct references without reading or writing the archive.
- **S6.** `IFactStore.FindManyAsync` returns one result per requested reference in order, including duplicates, unavailable versions and different value types. The lookup does not import facts.
- **S7.** `IFactStore.SaveAsync` preserves named empty slots alongside real version references after those slots are filled.
- **S8.** After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` creates a new desk for the same specialist with no reads inherited from the previous desk.
- **S9.** After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Token` starts active even if the previous process canceled that floor.
- **S10.** After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` uses the descriptions in the fresh scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take effect.
- **S11.** `AddFocusBatyr` shares one root within a service scope. Two service scopes using the same archive and address have independent working memory.
- **S12.** `Desk.GetAsync` takes a summary with 10,000 references without loading its inputs. A diagnostic lookup of 20 selected references uses one archive request.
- **S13.** `Desk.GetAllAsync` reads only visible facts from memory, without consulting the archive.

## P. Concurrent floors and desks

<!-- ticket 6 -->

The application can run independent service scopes concurrently. Within one run, child floors share the root’s lifetime.

- **P1.** When 64 clients under one company each run 30 turns in parallel, every client can read all 30 of its accumulating messages through `Scope.GetAllAsync` and each turn can read its own answer through `Scope.GetAsync`.
- **P2.** When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client floor, both messages are retained.
- **P3.** Calls to `Scope.Open` for the same address return the same scope object while it is reachable, including concurrent opens.
- **P5.** A write through `Desk.PutAsync` on one client leaves `Desk.Token` active on a desk that took an input with the same name on a sibling client.
- **P6.** Canceling one desk waiting on a deferred import leaves the shared load running for the other desk.
- **P8.** A write through a reopened `Scope` updates the shared input without canceling an existing desk or changing its earlier observations.
- **P9.** `Scope.Open` retains child scopes and their facts for the run. After the service scope ends, 10,000 clients, their turns and their desks are collectible.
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
- **W6.** When `Desk.ChangesAsync` reports a correction, the draft can still save an answer based on the original version and reopen the screen to see the correction.
- **W7.** Showing a card through `Desk.ChangesAsync` leaves the desk's recorded inputs and token as they were.
- **W8.** `Desk.ChangesAsync` delivers a correction written while the reader is still processing the first screen.
- **W9.** Concurrent `Desk.ChangesAsync` watches on the same desk and on different desks independently receive the final cards after parallel writes.
- **W10.** An active `Desk.ChangesAsync` watch keeps its desk alive. Once the watch ends the desk is collectible while the scope remains open.
- **W11.** Canceling the caller's token ends `Desk.ChangesAsync` with `OperationCanceledException`.
- **W12.** Canceling the scope ends `Desk.ChangesAsync` normally.
- **W13.** Canceling the desk alone leaves its `Desk.ChangesAsync` watch running.
- **W14.** `Desk.ChangesAsync` skips absent facts without calling a deferred loader or raising `Scope.Missing`.

<!-- ticket 12 -->

- **W15.** A stock write for one client causes no store reads by another client's `Desk.ChangesAsync` screen. A promotion written on their shared company floor wakes the screen.
- **W16.** `Desk.ChangesAsync` delivers every accumulated message in append order even when several arrive between screen reads.

- **W17.** When a deferred local message loads or a local write takes precedence, `Desk.ChangesAsync` reveals the older messages from higher floors and the local message exactly once in floor order.

## R. Cards and projections

- **R1.** `Desk.PeekCardsAsync` shows visible facts directly in desk order with their typed values, one source each and no rule. Peeking takes nothing.
- **R2.** `Desk.Take` records the exact sources and rule shown on this desk even after a new version arrives. It rejects a card from another desk.
- **R3.** `Desk.GetCardAsync` takes a single card. It records the observations behind an empty result and rejects multiple results without taking any of them.
- **R4.** `IProjection.ReadAsync` tracks both an absent slot and a withdrawal. Only real versions appear in sources, and taking the card records both observations.
- **R5.** `Desk.PeekCardsAsync` hides incomplete cards without loading inputs. Opening a card explicitly loads only the inputs its rule reads.
- **R6.** `IProjection.ReadManyAsync` preserves selection order. Taking three rows from twenty records only those versions and their shared rule.
- **R7.** `IProjection.Show` requires explicit references from the current selection for series rows and rejects an unobserved reference.
- **R8.** `Scope.Project` replaces the direct display for the named specialist even when the rule has no value. Other specialists keep their own display.
- **R9.** `Desk.PeekCardsAsync` rebuilds only projections whose inputs or rule changed.
- **R10.** `Desk.GetCardAsync` rejects inaccessible inputs before loading them and never substitutes a version from another client.
- **R11.** `Scope.Project` distinguishes names with the same value type and rejects a conflicting type for an existing card name.
- **R12.** `Desk.GetCardAsync` records the rule and all observed single inputs when a projection emits no rows. Peeking at that display records nothing.
- **R13.** `Scope.Project` lets a nearer floor replace an inherited display of the same type. A duplicate on one floor fails, and different specialists can use different display types.
- **R14.** `IProjection.Show` accepts a single source read alongside another in parallel and an empty selection. A later call cannot alter a completed display.
- **R15.** `Desk.PeekCardsAsync` hides a pending local source even when an ancestor has a value and the builder catches the interrupted read.
- **R16.** `Desk.OpenCardsAsync` loads the requested display without taking it. `IProjection.ReadAllAsync` includes newly appended entries and each row cites only its own entry.
- **R17.** `IProjection.ReadAllAsync` on an empty journal records its named empty slot when the desk takes a placeholder or explicitly requests a missing card.
- **R18.** `Desk.GetCardAsync` reports a missing direct input once. A preview of the same empty display is silent.

## W. Watching a deferred series
