# KindBuilder&lt;T&gt; reference

[Library API](index.md) · [Overview](kindbuilder.md)

## Operations

<a id="type-focusbatyr-kindbuilder-1"></a>

### KindBuilder&lt;T&gt;

[Source](../../src/FocusBatyr/KindBuilder.cs)

Declares the home floor and options for fact kind T.

<a id="type-focusbatyr-kindbuilder-1-liveson"></a>

#### LivesOn&lt;TFloor&gt;

Sets the home floor for the fact kind.

[Source](../../src/FocusBatyr/KindBuilder.cs)

**Returns:** KindBuilder&lt;T&gt;

<a id="type-focusbatyr-kindbuilder-1-accumulates"></a>

#### Accumulates

Keeps all entries active when new facts are appended.

[Source](../../src/FocusBatyr/KindBuilder.cs)

**Returns:** KindBuilder&lt;T&gt;

<a id="type-focusbatyr-kindbuilder-1-staleafter"></a>

#### StaleAfter

Sets the period after which an entry is stale.

[Source](../../src/FocusBatyr/KindBuilder.cs)

**Parameters**

| Name | Type |
| --- | --- |
| period | TimeSpan |

**Returns:** KindBuilder&lt;T&gt;

<a id="type-focusbatyr-kindbuilder-1-cascade"></a>

#### Cascade

Treats derived entries as stale when their inputs change.

[Source](../../src/FocusBatyr/KindBuilder.cs)

**Returns:** KindBuilder&lt;T&gt;
