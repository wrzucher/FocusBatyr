# FocusBatyrServiceCollectionExtensions reference

[Library API](index.md) · [Overview](focusbatyrservicecollectionextensions.md)

## Operations

<a id="type-focusbatyr-focusbatyrservicecollectionextensions"></a>

### FocusBatyrServiceCollectionExtensions

[Source](../../src/FocusBatyr/FocusBatyrServiceCollectionExtensions.cs)

Registers FocusBatyr services in a dependency injection container.

<a id="type-focusbatyr-focusbatyrservicecollectionextensions-addfocusbatyr"></a>

#### AddFocusBatyr

Registers a singleton FocusBatyr.ScopeStore that discovers services and validates declarations when first resolved.

[Source](../../src/FocusBatyr/FocusBatyrServiceCollectionExtensions.cs)

**Parameters**

| Name | Type |
| --- | --- |
| services | IServiceCollection |
| configure | Action&lt;FocusBatyrBuilder&gt; |

**Returns:** IServiceCollection
