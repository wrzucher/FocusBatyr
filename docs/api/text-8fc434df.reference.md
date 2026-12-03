# Text reference

[Library API](index.md) · [Overview](text-8fc434df.md)

## Operations

<a id="type-focusbatyr-text"></a>

### Text

[Source](../../src/FocusBatyr/Views.cs)

Text shown for a fact in a view.

<a id="type-focusbatyr-text-value"></a>

#### Value

Gets the text shown in the view.

[Source](../../src/FocusBatyr/Views.cs)

**Returns:** string

<a id="type-focusbatyr-text-facttype"></a>

#### FactType

Gets the kind of the source fact.

[Source](../../src/FocusBatyr/Views.cs)

**Returns:** Type

**Requirements**

- V5. `Text&lt;TFact&gt;` derives from `Text`, exposing `string Value` and `Type FactType` equal to `typeof(TFact)`. — [Source](../../tests/FocusBatyr.Tests/ViewRequirements.cs)
