# IFactResolver reference

[Library API](index.md) · [Overview](ifactresolver.md)

## Operations

<a id="type-focusbatyr-ifactresolver"></a>

### IFactResolver

Lets the application supply a fact requested by a desk.

<a id="type-focusbatyr-ifactresolver-resolveasync"></a>

#### ResolveAsync

Attempts to supply a missing fact by writing through an application desk.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| scope | Scope | The scope of the requesting desk. |
| key | FactKey | The requested fact's name and value type. |
| ct | CancellationToken | The requesting desk's cancellation token. |

**Returns:** Task

A task that completes when the attempt finishes.
