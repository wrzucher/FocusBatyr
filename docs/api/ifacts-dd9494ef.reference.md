# IFacts reference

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

<a id="type-focusbatyr-ifacts-1-getasync"></a>

#### GetAsync&lt;T&gt;

Projects a single value, computing the source when needed, or returns null when absent.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

<a id="type-focusbatyr-ifacts-1-getrequiredasync"></a>

#### GetRequiredAsync&lt;T&gt;

Projects a single value, computing the source when needed, or throws if it is unavailable.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T&gt;

<a id="type-focusbatyr-ifacts-1-getrequiredentryasync"></a>

#### GetRequiredEntryAsync&lt;T&gt;

Projects a single entry, computing the source when needed, or throws if it is unavailable.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

<a id="type-focusbatyr-ifacts-1-getallasync"></a>

#### GetAllAsync&lt;T&gt;

Projects active accumulating entries in floor and append order.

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

- V9. Elements in `IReadOnlyList&lt;Text&gt;` are ordered deterministically regardless of assembly reflection order: from root floor to leaf floor by each kind's home floor, then by the projection's `Order` (default `0`), then by `FactType.Name` (`StringComparer.Ordinal`). — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)

<a id="type-focusbatyr-ifacts-1-gettextsasync"></a>

#### GetTextsAsync

Computes missing or stale facts as needed and projects their text.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Text&gt;&gt;

**Requirements**

- V7. `As&lt;TView&gt;().GetTextsAsync()` resolves (via `GetAsync`, invoking providers for missing or stale kinds) and projects all kinds with a `Text&lt;TFact&gt;` projection for `TView`; `As&lt;TView&gt;().ReadTextsAsync()` projects only facts already stored in the chain without invoking any fact provider. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
- V8. For an `[Accumulates]` kind projected to `Text&lt;TFact&gt;`, `IReadOnlyList&lt;Text&lt;TFact&gt;&gt;` (and `IReadOnlyList&lt;Text&gt;` when not requested separately) yields one `Text&lt;TFact&gt;` per active entry in chronological order. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
