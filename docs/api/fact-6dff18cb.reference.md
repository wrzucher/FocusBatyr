# Fact&lt;T&gt; reference

[Library API](index.md) · [Overview](fact-6dff18cb.md)

## Operations

<a id="type-focusbatyr-fact-1"></a>

### Fact&lt;T&gt;

[Source](../../src/FocusBatyr/Fact.cs)

A fact with a typed value.

<a id="type-focusbatyr-fact-1-restore"></a>

#### Restore

Restores an existing version and its direct inputs without creating a new decision.

[Source](../../src/FocusBatyr/Fact.cs)

**Parameters**

| Name | Type |
| --- | --- |
| version | [FactRef](shared.md#type-focusbatyr-factref) |
| value | T? |
| author | string? |
| createdAt | DateTimeOffset |
| basedOn | IReadOnlyList&lt;[FactRef](shared.md#type-focusbatyr-factref)&gt; |

**Returns:** Fact&lt;T?&gt;

**Requirements**

- K19. `Fact<T>.Restore` rejects an empty version ID, blank names, unnamed references and self-references. A named empty input is valid. `FactKey<T>` rejects blank names. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-fact-1-value"></a>

#### Value

Gets the typed value, which can be null for a recorded decision.

[Source](../../src/FocusBatyr/Fact.cs)

**Returns:** T?
