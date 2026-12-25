# IProjection&lt;T&gt; reference

[Library API](index.md) · [Overview](iprojection.md)

## Operations

<a id="type-focusbatyr-iprojection-1"></a>

### IProjection&lt;T&gt;

Reads visible facts and produces rows for one display.

<a id="type-focusbatyr-iprojection-1-readasync"></a>

#### ReadAsync&lt;TSource&gt;

Observes a source for subsequent rows, including an absent slot.

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;TSource?&gt; |

**Returns:** Task&lt;Fact&lt;TSource?&gt;?&gt;

**Requirements**

- R4. `IProjection.ReadAsync` tracks both an absent slot and a withdrawal. Only real versions appear in sources, and taking the card records both observations. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-iprojection-1-readallasync"></a>

#### ReadAllAsync&lt;TSource&gt;

Reads the current series in order. Cite individual versions when showing rows.

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;TSource?&gt; |

**Returns:** Task&lt;IReadOnlyList&lt;Fact&lt;TSource?&gt;&gt;&gt;

**Requirements**

- R17. `IProjection.ReadAllAsync` on an empty journal records its named empty slot when the desk takes a placeholder or explicitly requests a missing card. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-iprojection-1-readmanyasync"></a>

#### ReadManyAsync&lt;TSource&gt;

Reads the selected versions in order. Each row must cite the versions it uses.

**Parameters**

| Name | Type |
| --- | --- |
| key | FactKey&lt;TSource?&gt; |
| selected | IReadOnlyList&lt;[FactRef](shared.md#type-focusbatyr-factref)&gt; |

**Returns:** Task&lt;IReadOnlyList&lt;Fact&lt;TSource?&gt;&gt;&gt;

**Requirements**

- R6. `IProjection.ReadManyAsync` preserves selection order. Taking three rows from twenty records only those versions and their shared rule. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-iprojection-1-show"></a>

#### Show

Displays a row with all single reads so far and the cited series entries.

**Parameters**

| Name | Type |
| --- | --- |
| value | T? |
| sources | [FactRef](shared.md#type-focusbatyr-factref)[] |

**Requirements**

- R7. `IProjection.Show` requires explicit references from the current selection for series rows and rejects an unobserved reference. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)
- R14. `IProjection.Show` accepts a single source read alongside another in parallel and an empty selection. A later call cannot alter a completed display. — [Source](../../tests/FocusBatyr.Tests/CardRequirements.cs)

<a id="type-focusbatyr-iprojection-1-token"></a>

#### Token

Gets the cancellation token of the viewing desk.

**Returns:** CancellationToken
