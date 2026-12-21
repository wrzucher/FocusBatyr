# IFactStore reference

[Library API](index.md) · [Overview](ifactstore.md)

## Operations

<a id="type-focusbatyr-ifactstore"></a>

### IFactStore

Persists and restores fact versions for an application.

<a id="type-focusbatyr-ifactstore-saveasync"></a>

#### SaveAsync

Saves a fact version on its home floor.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| floor | string | The stable path of the home floor. |
| fact | [StoredFact](#type-focusbatyr-storedfact) | The version to save. |
| ct | CancellationToken | The cancellation token for the save. |

**Returns:** Task

A task that completes when the version is saved.

<a id="type-focusbatyr-ifactstore-loadasync"></a>

#### LoadAsync

Loads a floor's saved versions in write order.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| floor | string | The stable path of the floor to load. |
| ct | CancellationToken | The cancellation token for the load. |

**Returns:** Task&lt;IReadOnlyList&lt;[StoredFact](#type-focusbatyr-storedfact)&gt;&gt;

The floor's saved versions.

<a id="type-focusbatyr-ifactstore-findasync"></a>

#### FindAsync

Finds a saved fact version independently of its floor.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| id | Guid | The version ID. |
| ct | CancellationToken | The cancellation token for the lookup. |

**Returns:** Task&lt;[StoredFact](#type-focusbatyr-storedfact)?&gt;

The saved version or null if it is absent.

## Models

<a id="type-focusbatyr-storedfact"></a>

### StoredFact

[Source](../../src/FocusBatyr/StoredFact.cs)

A saved fact version and the IDs and names of the inputs it took.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Id | Guid | The version ID. |
| Name | string | The fact's name. |
| Value | object? | The fact's value in the form supplied by the store. |
| Author | string? | The specialist who wrote the fact, if it was written at a desk. |
| CreatedAt | DateTimeOffset | The time the version was created. |
| BasedOn | IReadOnlyList&lt;(Guid Id, string Name)&gt; | The inputs, with System.Guid.Empty identifying a named empty slot. |
