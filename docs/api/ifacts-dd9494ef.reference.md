# IFacts&lt;TView&gt; reference

[Library API](index.md) · [Overview](ifacts-dd9494ef.md)

## Operations

<a id="type-focusbatyr-ifacts-1"></a>

### IFacts&lt;TView&gt;

Reads facts through the projections declared for TView.

<a id="type-focusbatyr-ifacts-1-readasync"></a>

#### ReadAsync&lt;T&gt;

Projects a stored single value, or returns null when absent.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

<a id="type-focusbatyr-ifacts-1-readentryasync"></a>

#### ReadEntryAsync&lt;T&gt;

Projects a stored single entry, including a stale entry.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;?&gt;

<a id="type-focusbatyr-ifacts-1-readallasync"></a>

#### ReadAllAsync&lt;T&gt;

Projects stored accumulating entries in floor and append order.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Entry&lt;T&gt;&gt;&gt;

<a id="type-focusbatyr-ifacts-1-resolveasync"></a>

#### ResolveAsync&lt;T&gt;

Projects a single value, computing the source when needed, or returns null when absent.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

<a id="type-focusbatyr-ifacts-1-resolverequiredasync"></a>

#### ResolveRequiredAsync&lt;T&gt;

Projects a single value, computing the source when needed, or throws if it is unavailable.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T&gt;

<a id="type-focusbatyr-ifacts-1-resolverequiredentryasync"></a>

#### ResolveRequiredEntryAsync&lt;T&gt;

Projects a single entry, computing the source when needed, or throws if it is unavailable.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

<a id="type-focusbatyr-ifacts-1-getallasync"></a>

#### GetAllAsync&lt;T&gt;

Projects stored accumulating entries and records a view episode without running a fact provider.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Entry&lt;T&gt;&gt;&gt;

<a id="type-focusbatyr-ifacts-1-readtextsasync"></a>

#### ReadTextsAsync

Projects text from stored facts, including stale facts.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Text&gt;&gt;

**Requirements**

- V9. Elements in `IReadOnlyList<Text>` are ordered deterministically regardless of assembly reflection order: from root floor to leaf floor by each kind's home floor, then by the projection's `Order` (default `0`), then by `FactType.Name` (`StringComparer.Ordinal`). — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

<a id="type-focusbatyr-ifacts-1-resolvetextsasync"></a>

#### ResolveTextsAsync

Computes missing or stale facts as needed and projects their text.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Text&gt;&gt;

**Requirements**

- L8. Open text lists place local projections after floor projections. The episode records the exact shown text and the local source entry. Passive reads after the call show only stored floor facts. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
- V7. `As<TView>().ResolveTextsAsync()` resolves (via `ResolveAsync`, invoking providers for missing or stale kinds) and projects all kinds with a `Text<TFact>` projection for `TView`; `As<TView>().ReadTextsAsync()` projects only facts already stored in the chain without invoking any fact provider. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
- V8. For an `[Accumulates]` kind projected to `Text<TFact>`, `IReadOnlyList<Text<TFact>>` (and `IReadOnlyList<Text>` when not requested separately) yields one `Text<TFact>` per active entry in chronological order. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
