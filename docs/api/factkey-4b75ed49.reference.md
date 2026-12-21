# FactKey reference

[Library API](index.md) · [Overview](factkey-4b75ed49.md)

## Operations

<a id="type-focusbatyr-factkey"></a>

### FactKey

[Source](../../src/FocusBatyr/FactKey.cs)

Identifies a fact by name and value type.

<a id="type-focusbatyr-factkey-op_implicit"></a>

#### op_Implicit

Uses a type's name as its fact name.

[Source](../../src/FocusBatyr/FactKey.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| type | Type | The type of the fact's value. |

**Returns:** FactKey

<a id="type-focusbatyr-factkey-name"></a>

#### Name

Gets the fact's name.

[Source](../../src/FocusBatyr/FactKey.cs)

**Returns:** string

**Requirements**

- K1. A `FactKey<T>` field initialized without an explicit name exposes the field name through `FactKey.Name` and the value type `T` through `FactKey.Type`. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-factkey-type"></a>

#### Type

Gets the fact's value type.

[Source](../../src/FocusBatyr/FactKey.cs)

**Returns:** Type
