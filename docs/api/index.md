# Library API

## Domains

- [AccumulatesAttribute](accumulatesattribute.md) — Declares that a kind keeps all entries active when new facts are appended.

- [Entry](entry.md) — A stored version of a fact and its write metadata.

- [FocusBatyrBuilder](focusbatyrbuilder.md) — Collects floor and fact-kind declarations for a FocusBatyr store.

- [FocusBatyrServiceCollectionExtensions](focusbatyrservicecollectionextensions.md) — Registers FocusBatyr services in a dependency injection container.

- [FocusMissingFactException](focusmissingfactexception.md) — Reports that a required fact could not be obtained.

- [IFacts](ifacts-8baa54ce.md) — Reads facts within the current chain and operation.

- [IFacts](ifacts-dd9494ef.md) — Reads facts through the projections declared for TView.

- [KindBuilder](kindbuilder.md) — Declares the home floor and options for fact kind T.

- [LivesOnAttribute](livesonattribute.md) — Declares the home floor for a fact kind.

- [ProjectsAttribute](projectsattribute.md) — Marks a service method as a projection for TView.

- [ProvidesAttribute](providesattribute-8622ad08.md) — Marks a service method as the provider for its return fact kind.

- [ProvidesAttribute](providesattribute-8563b797.md) — Marks a service method as a fact provider that reads through TView.

- [Scope](scope.md) — A handle to the chain of floors ending at the current floor.

- [ScopeStore](scopestore.md) — Owns the in-memory floors and entry history for a FocusBatyr registration.

- [StaleAfterAttribute](staleafterattribute.md) — Declares the period after which an entry of the kind is stale.

- [StaleBehaviorAttribute](stalebehaviorattribute.md) — Declares the kind's response to changes in its input facts.

- [Text](text-8fc434df.md) — Text shown for a fact in a view.

- [Text](text-f5222214.md) — Text shown for a fact of kind TFact.

## Models

- [EntryId](shared.md#type-focusbatyr-entryid) — Identifies a fact entry, including a replaced version.

- [Key&lt;TFloor&gt;](shared.md#type-focusbatyr-key-1) — Identifies the key of a floor in a provider's current chain.
