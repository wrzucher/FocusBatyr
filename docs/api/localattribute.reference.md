# LocalAttribute reference

[Library API](index.md) · [Overview](localattribute.md)

## Operations

<a id="type-focusbatyr-localattribute"></a>

### LocalAttribute

[Source](../../src/FocusBatyr/FactKinds.cs)

Declares that a fact kind lives in the calling provider's local area instead of on a floor.

<a id="type-focusbatyr-localattribute-ctor"></a>

#### LocalAttribute

Declares the fact kind as call-local: it has no home floor.

[Source](../../src/FocusBatyr/FactKinds.cs)

**Requirements**

- L1. A `[Local]` kind has no home floor. Combining `[Local]` with `[LivesOn<TFloor>]`, `[Accumulates]`, `[StaleAfter]`, `[StaleBehavior]`, a fluent home floor or a floor-bound `Provide` fails at registration. Setting, confirming, retracting or marking a local kind stale on a floor fails. — [Source](../../tests/FocusBatyr.Tests/LocalRequirements.cs)
