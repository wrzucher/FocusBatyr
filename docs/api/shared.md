# Shared models

[Library API](index.md)

## Models

<a id="type-focusbatyr-entryid"></a>

### EntryId

[Source](../../src/FocusBatyr/Entry.cs)

Identifies a fact entry, including a replaced version.

#### Data

| Name | Type | Description |
| --- | --- | --- |
| Value | Guid | Gets the unique value assigned by the store. |

<a id="type-focusbatyr-fact-1"></a>

### Fact&lt;T&gt;

[Source](../../src/FocusBatyr/Fact.cs)

Identifies a runtime-named fact with a specific value type.

#### Computed properties

| Name | Type | Description |
| --- | --- | --- |
| Name | string | Gets the runtime name of the fact. |
