# StaleBehaviorAttribute reference

[Library API](index.md) · [Overview](stalebehaviorattribute.md)

## Operations

<a id="type-focusbatyr-stalebehaviorattribute"></a>

### StaleBehaviorAttribute

[Source](../../src/FocusBatyr/FactKinds.cs)

Declares the kind's response to changes in its input facts.

<a id="type-focusbatyr-stalebehaviorattribute-ctor"></a>

#### StaleBehaviorAttribute

Declares the specified behavior for input changes.

[Source](../../src/FocusBatyr/FactKinds.cs)

**Parameters**

| Name | Type |
| --- | --- |
| behavior | [StaleBehavior](#type-focusbatyr-stalebehavior) |

## Models

<a id="type-focusbatyr-stalebehavior"></a>

### StaleBehavior

Specifies how changes to input facts affect a derived fact.

| Value | Description |
| --- | --- |
| NoAction = 0 | Leaves the derived fact unchanged. |
| Cascade = 1 | Treats the derived fact as stale. |
