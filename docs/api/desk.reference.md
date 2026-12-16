# Desk reference

[Library API](index.md) · [Overview](desk.md)

## Operations

<a id="type-focusbatyr-desk"></a>

### Desk

[Source](../../src/FocusBatyr/Desk.cs)

The text cards supplied to a view provider for one result version.

<a id="type-focusbatyr-desk-cards"></a>

#### Cards

Gets the cards in projection order, including repeated displays of the same source.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** IReadOnlyList&lt;[ShownCard](#type-focusbatyr-showncard)&gt;

## Models

<a id="type-focusbatyr-showncard"></a>

### ShownCard

[Source](../../src/FocusBatyr/Desk.cs)

A rendered text and the exact fact version it came from.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Source | [EntryId](shared.md#type-focusbatyr-entryid) | Gets the source version for retrieval by ID. |
| FactType | Type | Gets the kind of the source fact. |
| Text | string | Gets the original rendered text. |
