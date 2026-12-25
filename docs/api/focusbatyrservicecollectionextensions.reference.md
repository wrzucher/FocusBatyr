# FocusBatyrServiceCollectionExtensions reference

[Library API](index.md) · [Overview](focusbatyrservicecollectionextensions.md)

## Operations

<a id="type-focusbatyr-focusbatyrservicecollectionextensions"></a>

### FocusBatyrServiceCollectionExtensions

[Source](../../src/FocusBatyr/FocusBatyrServiceCollectionExtensions.cs)

Registers FocusBatyr in a dependency injection container.

<a id="type-focusbatyr-focusbatyrservicecollectionextensions-addfocusbatyr"></a>

#### AddFocusBatyr

Registers one root per service scope and discovers fact descriptions when it is resolved.

[Source](../../src/FocusBatyr/FocusBatyrServiceCollectionExtensions.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| services | IServiceCollection | The application's service collection. |
| assemblies | Assembly[] | Assemblies containing floor types and attributed fact types and key fields. |

**Returns:** IServiceCollection

The service collection.
