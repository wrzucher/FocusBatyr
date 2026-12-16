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

- F1. Floor nesting is declared in types (`IFloor` for a root, `IFloor<TParent>` for a nested floor); an unregistered parent floor or a cycle in floor types fails at registration. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)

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

- K1. Every non-local fact kind declares its home floor and options (`[LivesOn<TFloor>]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`) via attributes, fluent `Kind<T>(...)`, or both when identical; a non-local kind without a home floor or with conflicting declarations fails at registration. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)
- K2. Two fact kinds sharing the same simple type name across different namespaces fail at registration. — [Source](../../tests/FocusBatyr.Tests/KindRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-providersfromassemblyof"></a>

#### ProvidersFromAssemblyOf&lt;T&gt;

Registers providers declared in the assembly containing T.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

**Requirements**

- D3. An implementation type found through several registrations, or through a registration and `…FromAssemblyOf`, takes part once. — [Source](../../tests/FocusBatyr.Tests/DiscoveryRequirements.cs)
- P1. A method marked `[Provides]` or `[Provides<TView>]` computes the kind of its return type (`T`, `T?`, `Task<T>`, `Task<T?>`, `ValueTask<T>`, `ValueTask<T?>`); two providers for the same kind fail at registration, naming both. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
- P7. Service parameters `CancellationToken`, `Key<TFloor>`, `Key<TFloor>?`, and `IFacts` (on `[Provides]`) or `IFacts<TView>` (on `[Provides<TView>]`) are supplied by the library; any unregistered parameter type fails at registration. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)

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

- V2. A method marked `[Projects<TView>(Order = 0)]` (or registered fluently with optional `Order`) translates one existing `TFact` parameter into a non-nullable `TShown` return type (`TShown`, `Task<TShown>`, or `ValueTask<TShown>`), optionally accepting `Key<TFloor>`, `Key<TFloor>?`, and `CancellationToken`; declaring zero or multiple fact parameters, `IFacts`, or a nullable return on `[Projects<TView>]` fails at registration. When `TFact` is absent, the projection is not called. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

<a id="type-focusbatyr-focusbatyrbuilder-allowasis"></a>

#### AllowAsIs&lt;TView, TFact&gt;

Allows the view to read the specified fact kind unchanged.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Returns:** FocusBatyrBuilder

**Requirements**

- V3. `.AllowAsIs<TView, TFact>()` permits `TView` to read `TFact` unchanged without a `[Projects<TView>]` method. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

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

<a id="type-focusbatyr-focusbatyrbuilder-provide"></a>

#### Provide&lt;TView, TFloor, TFact&gt;

Registers a function that computes the fact for the view.

[Source](../../src/FocusBatyr/FocusBatyrBuilder.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| provide | Func&lt;IServiceProvider, IFacts&lt;TView&gt;, [Key](#type-focusbatyr-key-1)&lt;TFloor&gt;, CancellationToken, Task&lt;TFact?&gt;&gt; | Receives the operation's service scope, view facts, home floor key, and cancellation token. |

**Returns:** FocusBatyrBuilder

**Requirements**

- P15. `.Provide<TView, TFloor, TFact>(provide)` registers `provide` as a provider of `TFact` for `TView` that follows the rules of `[Provides<TView>]`. It receives the operation's service scope, `IFacts<TView>`, `Key<TFloor>` and the `CancellationToken`, and records the delegate method's declaring type as author. A `TFloor` other than `TFact`'s home floor fails at registration. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)

## Models

<a id="type-focusbatyr-key-1"></a>

### Key&lt;TFloor&gt;

[Source](../../src/FocusBatyr/Providers.cs)

Identifies the key of a floor in a provider's current chain.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Value | string | Gets the string key of the floor. |

**Requirements for `Value`**

- F7. `Key<TFloor>` supplies the string key of `TFloor` from the current chain (or `null` when requested as `Key<TFloor>?` and `TFloor` is not in the chain); requesting required `Key<TFloor>` when `TFloor` is not in the chain throws an error. — [Source](../../tests/FocusBatyr.Tests/ProviderRequirements.cs)
