# Library API

## Domains

- [AccumulatesAttribute](accumulatesattribute.md) — Keeps each decision for this fact available in floor reads.

- [Card](card-b805b772.md) — A display produced for one desk, with its original evidence.

- [Card&lt;T&gt;](card-b9041739.md) — A card with a typed display value.

- [Desk](desk.md) — A specialist's list of available facts and the inputs and outputs of one call.

- [Fact](fact-3577e6d4.md) — Describes a recorded version without exposing an untyped value.

- [FactKey](factkey-4b75ed49.md) — Identifies a fact by name and value type.

- [FactKey&lt;T&gt;](factkey-8c5a4534.md) — Identifies a named fact with a typed value.

- [Fact&lt;T&gt;](fact-6dff18cb.md) — A fact with a typed value.

- [FocusBatyrServiceCollectionExtensions](focusbatyrservicecollectionextensions.md) — Registers FocusBatyr in a dependency injection container.

- [FocusException](focusexception.md) — Reports a violation of a FocusBatyr rule.

- [IFactStore](ifactstore.md) — An optional diagnostic archive. Working reads use the current turn's memory.

- [IFloor](ifloor-da70da46.md) — Identifies a floor within its parent scope.

- [IFloor&lt;TParent&gt;](ifloor-5b787b92.md) — Declares the floor type immediately above this floor.

- [IProjection&lt;T&gt;](iprojection.md) — Reads visible facts and produces rows for one display.

- [ISpecialist](ispecialist.md) — The code, model, or person who makes decisions at a desk.

- [IsolatedAttribute](isolatedattribute.md) — Prevents desks on or below this floor from writing to floors above it.

- [LivesOnAttribute&lt;TFloor&gt;](livesonattribute.md) — Assigns the floor on which decisions for this fact are written.

- [OneOfAttribute&lt;TSource&gt;](oneofattribute.md) — Limits a string property to values in a source fact on the writer's desk.

- [Scope](scope.md) — An opened floor with access to its ancestors' facts and descriptions.

- [ScopeAddress](scopeaddress.md) — Identifies a floor by the names and keys from the top floor to that floor.

- [SeenByAttribute](seenbyattribute.md) — Includes this fact on the automatic desks of the specified specialists.

## Models

- [FactRef](shared.md#type-focusbatyr-factref) — Identifies one version, or a named empty slot when the ID is empty.
