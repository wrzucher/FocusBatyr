# Library API

## Domains

- [AccumulatesAttribute](accumulatesattribute.md) — Declares that a kind keeps all entries active when new facts are appended.

- [AuthoredScope](authoredscope.md) — A scope handle that supplies the author for named writes.

- [Entry&lt;T&gt;](entry.md) — A stored version of a fact and its write metadata.

- [FocusBatyrBuilder](focusbatyrbuilder.md) — Collects floor and fact-kind declarations for a FocusBatyr store.

- [FocusBatyrServiceCollectionExtensions](focusbatyrservicecollectionextensions.md) — Registers FocusBatyr services in a dependency injection container.

- [FocusConfigurationException](focusconfigurationexception.md) — Reports an invalid FocusBatyr declaration.

- [FocusCycleException](focuscycleexception.md) — Reports a cycle in fact computation.

- [FocusException](focusexception.md) — Reports an error while resolving a fact.

- [FocusMissingFactException](focusmissingfactexception.md) — Reports that a required fact could not be obtained.

- [IFacts](ifacts-8baa54ce.md) — Reads facts within the current chain and operation.

- [IFacts&lt;TView&gt;](ifacts-dd9494ef.md) — Reads facts through the projections declared for TView.

- [IFloor](ifloor-da70da46.md) — Marks a root floor when the type declares no parent.

- [IFloor&lt;TParent&gt;](ifloor-5b787b92.md) — Marks a floor nested directly under TParent.

- [IView](iview.md) — Marks a view whose projections define what its consumers can read.

- [KindBuilder&lt;T&gt;](kindbuilder.md) — Declares the home floor and options for fact kind T.

- [LivesOnAttribute&lt;TFloor&gt;](livesonattribute.md) — Declares the home floor for a fact kind.

- [LocalAttribute](localattribute.md) — Declares that a fact kind lives in the calling provider's local area instead of on a floor.

- [ProjectsAttribute&lt;TView&gt;](projectsattribute.md) — Marks a service method as a projection for TView.

- [ProvidesAttribute](providesattribute-8622ad08.md) — Marks a service method as the provider for its return fact kind.

- [ProvidesAttribute&lt;TView&gt;](providesattribute-8563b797.md) — Marks a service method as a fact provider that reads through TView.

- [Scope](scope.md) — A handle to the chain of floors ending at the current floor.

- [ScopeStore](scopestore.md) — Owns the in-memory floors and entry history for a FocusBatyr registration.

- [StaleAfterAttribute](staleafterattribute.md) — Declares the period after which an entry of the kind is stale.

- [StaleBehaviorAttribute](stalebehaviorattribute.md) — Declares the kind's response to changes in its input facts.

- [Text](text-8fc434df.md) — Text shown for a fact in a view.

- [Text&lt;TFact&gt;](text-f5222214.md) — Text shown for a fact of kind TFact.

## Models

- [EntryId](shared.md#type-focusbatyr-entryid) — Identifies a fact entry, including a replaced version.

- [Fact&lt;T&gt;](shared.md#type-focusbatyr-fact-1) — Identifies a runtime-named fact with a specific value type.
