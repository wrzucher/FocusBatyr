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
