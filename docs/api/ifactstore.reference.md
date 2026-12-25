# IFactStore reference

[Library API](index.md) · [Overview](ifactstore.md)

## Operations

<a id="type-focusbatyr-ifactstore"></a>

### IFactStore

An optional diagnostic archive. Working reads use the current turn's memory.

<a id="type-focusbatyr-ifactstore-saveasync"></a>

#### SaveAsync&lt;T&gt;

Persists a new version and its direct references before publishing it in the turn.

**Parameters**

| Name | Type |
| --- | --- |
| floor | ScopeAddress |
| fact | Fact&lt;T?&gt; |
| ct | CancellationToken |

**Returns:** Task

**Requirements**

- S7. `IFactStore.SaveAsync` preserves named empty slots alongside real version references after those slots are filled.

<a id="type-focusbatyr-ifactstore-findmanyasync"></a>

#### FindManyAsync

Looks up exact versions in request order, retaining duplicates and reporting empty or missing slots as null. A recorded null value still has a fact. Incompatible schemas and storage failures must surface as errors.

**Parameters**

| Name | Type |
| --- | --- |
| requested | IReadOnlyList&lt;[FactRef](shared.md#type-focusbatyr-factref)&gt; |
| ct | CancellationToken |

**Returns:** Task&lt;IReadOnlyList&lt;[FactLookup](#type-focusbatyr-factlookup)&gt;&gt;

**Requirements**

- S6. `IFactStore.FindManyAsync` returns one result per requested reference in order, including duplicates, unavailable versions and different value types. The lookup does not import facts.

## Models

<a id="type-focusbatyr-factlookup"></a>

### FactLookup

[Source](../../src/FocusBatyr/IFactStore.cs)

Pairs a requested version with its archived fact, or null for an unavailable version.

#### Data

| Name | Type |
| --- | --- |
| Requested | [FactRef](shared.md#type-focusbatyr-factref) |
| Found | Fact? |
