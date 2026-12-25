# ScopeAddress reference

[Library API](index.md) · [Overview](scopeaddress.md)

## Operations

<a id="type-focusbatyr-scopeaddress"></a>

### ScopeAddress

[Source](../../src/FocusBatyr/ScopeAddress.cs)

Identifies a floor by the names and keys from the top floor to that floor.

<a id="type-focusbatyr-scopeaddress-tostring"></a>

#### ToString

Returns the canonical address with escaped names and keys.

[Source](../../src/FocusBatyr/ScopeAddress.cs)

**Returns:** string

<a id="type-focusbatyr-scopeaddress-equals-501afa87"></a>

#### Equals

[Source](../../src/FocusBatyr/ScopeAddress.cs)

**Parameters**

| Name | Type |
| --- | --- |
| other | ScopeAddress? |

**Returns:** bool

<a id="type-focusbatyr-scopeaddress-equals-fecd61c4"></a>

#### Equals

[Source](../../src/FocusBatyr/ScopeAddress.cs)

**Parameters**

| Name | Type |
| --- | --- |
| obj | object? |

**Returns:** bool

<a id="type-focusbatyr-scopeaddress-gethashcode"></a>

#### GetHashCode

[Source](../../src/FocusBatyr/ScopeAddress.cs)

**Returns:** int

<a id="type-focusbatyr-scopeaddress-floors"></a>

#### Floors

Gets the floor names and keys in order from the top floor.

[Source](../../src/FocusBatyr/ScopeAddress.cs)

**Returns:** IReadOnlyList&lt;[FloorAddress](#type-focusbatyr-flooraddress)&gt;

**Requirements**

- F6. `ScopeAddress.Floors` lists the short floor names and keys from the top floor down. `ScopeAddress.ToString` gives the canonical address using those names and keys. — [Source](../../tests/FocusBatyr.Tests/FloorRequirements.cs)

## Models

<a id="type-focusbatyr-flooraddress"></a>

### FloorAddress

[Source](../../src/FocusBatyr/ScopeAddress.cs)

Identifies one floor within its parent.

#### Data

| Name | Type |
| --- | --- |
| Name | string |
| Key | string |
