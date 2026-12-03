# IFacts reference

[Library API](index.md) · [Overview](ifacts-8baa54ce.md)

## Operations

<a id="type-focusbatyr-ifacts"></a>

### IFacts

Reads facts within the current chain and operation.

<a id="type-focusbatyr-ifacts-readasync"></a>

#### ReadAsync&lt;T&gt;

Reads a stored single value, including a stale value.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

<a id="type-focusbatyr-ifacts-readentryasync"></a>

#### ReadEntryAsync&lt;T&gt;

Reads a stored single entry, including a stale entry.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;?&gt;

<a id="type-focusbatyr-ifacts-readallasync"></a>

#### ReadAllAsync&lt;T&gt;

Reads stored accumulating entries in floor and append order.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Entry&lt;T&gt;&gt;&gt;

<a id="type-focusbatyr-ifacts-getasync"></a>

#### GetAsync&lt;T&gt;

Gets a single value, computing it when needed.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T?&gt;

<a id="type-focusbatyr-ifacts-getrequiredasync"></a>

#### GetRequiredAsync&lt;T&gt;

Gets a single value, computing it when needed, or throws if it is unavailable.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;T&gt;

<a id="type-focusbatyr-ifacts-getrequiredentryasync"></a>

#### GetRequiredEntryAsync&lt;T&gt;

Gets a single entry, computing it when needed, or throws if it is unavailable.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;Entry&lt;T&gt;&gt;

<a id="type-focusbatyr-ifacts-getallasync"></a>

#### GetAllAsync&lt;T&gt;

Gets stored accumulating entries in floor and append order.

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;Entry&lt;T&gt;&gt;&gt;
