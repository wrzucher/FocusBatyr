# Library API

## Domains

- [AccumulatesAttribute](accumulatesattribute.md) — Keeps each decision for this fact available in floor reads.

- [Desk](desk.md) — A specialist's list of available facts and the inputs the specialist took.

- [Fact](fact-3577e6d4.md) — A recorded fact and its original inputs.

- [FactKey](factkey-4b75ed49.md) — Identifies a fact by name and value type.

- [FactKey&lt;T&gt;](factkey-8c5a4534.md) — Identifies a named fact with a typed value.

- [Fact&lt;T&gt;](fact-6dff18cb.md) — A fact with a typed value.

- [FocusBatyrServiceCollectionExtensions](focusbatyrservicecollectionextensions.md) — Registers FocusBatyr in a dependency injection container.

- [FocusException](focusexception.md) — Reports a violation of a FocusBatyr rule.

- [IFactResolver](ifactresolver.md) — Lets the application supply a fact requested by a desk.

- [IFactStore](ifactstore.md) — Appends and reads fact versions for an application.

- [IFloor](ifloor-da70da46.md) — Identifies a floor within its parent scope.

- [IFloor&lt;TParent&gt;](ifloor-5b787b92.md) — Declares the floor type immediately above this floor.

- [ISpecialist](ispecialist.md) — The code, model, or person who makes decisions at a desk.

- [IsolatedAttribute](isolatedattribute.md) — Prevents desks on or below this floor from writing to floors above it.

- [LivesOnAttribute&lt;TFloor&gt;](livesonattribute.md) — Assigns the floor on which decisions for this fact are written.

- [OneOfAttribute&lt;TSource&gt;](oneofattribute.md) — Limits a string property to values in a source fact on the writer's desk.

- [Scope](scope.md) — An opened floor with access to its ancestors' facts and descriptions.

- [ScopeAddress](scopeaddress.md) — Identifies a floor by the names and keys from the top floor to that floor.

- [SeenByAttribute](seenbyattribute.md) — Includes this fact on the automatic desks of the specified specialists.
