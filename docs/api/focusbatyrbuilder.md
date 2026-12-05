# FocusBatyrBuilder

Collects floor and fact-kind declarations for a FocusBatyr store.

[Library API](index.md) · [Reference](focusbatyrbuilder.reference.md)

## Operations

- [FloorsFromAssemblyOf&lt;T&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-floorsfromassemblyof) — Registers closed floor types declared in the assembly containing T.

- [FactsFromAssemblyOf&lt;T&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-factsfromassemblyof) — Registers closed fact kinds declared by attributes in the assembly containing T.

- [Kind&lt;T&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-kind) — Declares the home floor and options for T.

- [ProvidersFromAssemblyOf&lt;T&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-providersfromassemblyof) — Registers providers declared in the assembly containing T.

- [ViewsFromAssemblyOf&lt;T&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-viewsfromassemblyof) — Registers closed view types declared in the assembly containing T.

- [ProjectionsFromAssemblyOf&lt;T&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-projectionsfromassemblyof) — Registers projection methods declared in the assembly containing T.

- [AllowAsIs&lt;TView, TFact&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-allowasis) — Allows the view to read the specified fact kind unchanged.

- [Project&lt;TView, TFact, TShown&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-project) — Registers a function that projects the specified fact for the view.

- [Provide&lt;TView, TFloor, TFact&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-focusbatyrbuilder-provide) — Registers a function that computes the fact for the view.

## Models

- [Key&lt;TFloor&gt;](focusbatyrbuilder.reference.md#type-focusbatyr-key-1) — Identifies the key of a floor in a provider's current chain.
