# FocusBatyrBuilder reference

[Library API](index.md) · [Overview](focusbatyrbuilder.md)

## Operations

<a id="type-focusbatyr-focusbatyrbuilder"></a>

### FocusBatyrBuilder

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

Collects floor and fact-kind declarations for a FocusBatyr store.

<a id="type-focusbatyr-focusbatyrbuilder-floorsfromassemblyof"></a>

#### FloorsFromAssemblyOf&lt;T&gt;

Registers closed floor types declared in the assembly containing T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

**Requirements**

- F1. Floor nesting is declared in types (`IFloor` for a root, `IFloor&lt;TParent&gt;` for a nested floor); an unregistered parent floor or a cycle in floor types fails at registration. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-factsfromassemblyof"></a>

#### FactsFromAssemblyOf&lt;T&gt;

Registers closed fact kinds declared by attributes in the assembly containing T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

<a id="type-focusbatyr-focusbatyrbuilder-kind"></a>

#### Kind&lt;T&gt;

Declares the home floor and options for T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Parameters**

| Name | Type |
| --- | --- |
| declare | Action&lt;KindBuilder&lt;T&gt;&gt; |

**Returns:** FocusBatyrBuilder

**Requirements**

- K1. Every fact kind declares its home floor and options (`[LivesOn&lt;TFloor&gt;]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`) via attributes, fluent `Kind&lt;T&gt;(...)`, or both when identical; a kind without a home floor or with conflicting declarations fails at registration. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- K2. Two fact kinds sharing the same simple type name across different namespaces fail at registration. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-providersfromassemblyof"></a>

#### ProvidersFromAssemblyOf&lt;T&gt;

Registers providers declared in the assembly containing T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

**Requirements**

- P1. A method marked `[Provides]` or `[Provides&lt;TView&gt;]` computes the kind of its return type (`T`, `T?`, `Task&lt;T&gt;`, `Task&lt;T?&gt;`, `ValueTask&lt;T&gt;`, `ValueTask&lt;T?&gt;`); two providers for the same kind fail at registration, naming both. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P7. Service parameters `CancellationToken`, `Key&lt;TFloor&gt;`, `Key&lt;TFloor&gt;?`, and `IFacts` (on `[Provides]`) or `IFacts&lt;TView&gt;` (on `[Provides&lt;TView&gt;]`) are supplied by the library; any unregistered parameter type fails at registration. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-viewsfromassemblyof"></a>

#### ViewsFromAssemblyOf&lt;T&gt;

Registers closed view types declared in the assembly containing T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

<a id="type-focusbatyr-focusbatyrbuilder-projectionsfromassemblyof"></a>

#### ProjectionsFromAssemblyOf&lt;T&gt;

Registers projection methods declared in the assembly containing T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

**Requirements**

- V2. A method marked `[Projects&lt;TView&gt;(Order = 0)]` (or registered fluently with optional `Order`) translates one existing `TFact` parameter into a non-nullable `TShown` return type (`TShown`, `Task&lt;TShown&gt;`, or `ValueTask&lt;TShown&gt;`), optionally accepting `Key&lt;TFloor&gt;`, `Key&lt;TFloor&gt;?`, and `CancellationToken`; declaring zero or multiple fact parameters, `IFacts`, or a nullable return on `[Projects&lt;TView&gt;]` fails at registration. When `TFact` is absent, the projection is not called. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-allowasis"></a>

#### AllowAsIs&lt;TView, TFact&gt;

Allows the view to read the specified fact kind unchanged.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

**Requirements**

- V3. `.AllowAsIs&lt;TView, TFact&gt;()` permits `TView` to read `TFact` unchanged without a `[Projects&lt;TView&gt;]` method. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-project"></a>

#### Project&lt;TView, TFact, TShown&gt;

Registers a function that projects the specified fact for the view.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Parameters**

| Name | Type |
| --- | --- |
| project | Func&lt;TFact, TShown&gt; |
| order | int |

**Returns:** FocusBatyrBuilder
