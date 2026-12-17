# AuthoredScope reference

[Library API](index.md) · [Overview](authoredscope.md)

## Operations

<a id="type-focusbatyr-authoredscope"></a>

### AuthoredScope

[Source](../../src/FocusBatyr/AuthoredScope.cs)

A scope handle that supplies the author for named writes.

<a id="type-focusbatyr-authoredscope-setasync"></a>

#### SetAsync&lt;T&gt;

Writes a named fact to the current floor with the bound author and returns its new version's ID.

[Source](../../src/FocusBatyr/AuthoredScope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| fact | [Fact](shared.md#type-focusbatyr-fact-1)&lt;T&gt; |
| value | T |
| ct | CancellationToken |

**Returns:** Task&lt;[EntryId](shared.md#type-focusbatyr-entryid)&gt;

<a id="type-focusbatyr-authoredscope-then"></a>

#### Then&lt;TFloor&gt;

Opens a direct child floor with the same author.

[Source](../../src/FocusBatyr/AuthoredScope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| key | string |

**Returns:** AuthoredScope

<a id="type-focusbatyr-authoredscope-nextasync"></a>

#### NextAsync&lt;TFloor&gt;

Opens the next sequential child floor of the specified type with the same author.

[Source](../../src/FocusBatyr/AuthoredScope.cs)

**Parameters**

| Name | Type |
| --- | --- |
| ct | CancellationToken |

**Returns:** Task&lt;AuthoredScope&gt;

<a id="type-focusbatyr-authoredscope-at"></a>

#### At&lt;TFloor&gt;

Returns a handle with the same author for the chain ending at the specified floor type.

[Source](../../src/FocusBatyr/AuthoredScope.cs)

**Returns:** AuthoredScope
