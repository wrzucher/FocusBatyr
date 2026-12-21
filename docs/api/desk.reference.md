# Desk reference

[Library API](index.md) · [Overview](desk.md)

## Operations

<a id="type-focusbatyr-desk"></a>

### Desk

[Source](../../src/FocusBatyr/Desk.cs)

A specialist's list of available facts and the inputs the specialist took.

<a id="type-focusbatyr-desk-getasync"></a>

#### GetAsync&lt;T&gt;

Reads one fact on the desk and records it as an input.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| key | FactKey&lt;T&gt;? | The named fact key, when reading by name. |

**Returns:** Task&lt;Fact&lt;T&gt;?&gt;

The current fact or null if it is absent.

**Requirements**

- V4. `Desk.GetAsync` throws `FocusException` for a request outside the desk's fact list.
- K2. `Desk.GetAsync` reads two class-based facts independently when their distinct types wrap values of the same type. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K3. `Desk.GetAsync` reads named facts by their `FactKey<T>`. Two keys with different names can identify separate facts of the same value type. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-desk-getallasync"></a>

#### GetAllAsync

Reads all visible values and records the facts taken from the desk.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** Task&lt;IReadOnlyList&lt;Fact&gt;&gt;

The taken facts that have non-null values.

**Requirements**

- V5. `Desk.GetAllAsync` returns the available facts on the desk in one read, including all current decisions for a visible accumulating fact.
- V6. `Desk.GetAllAsync` leaves out facts whose value is `null`. The next `Desk.PutAsync` records those facts as taken in `Fact.BasedOn`.

<a id="type-focusbatyr-desk-putasync-7b7aa6c5"></a>

#### PutAsync&lt;T&gt;

Records a decision using the value type's fact name.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| value | T? | The decision value, including null to record an empty decision. |

**Returns:** Task&lt;Fact&lt;T&gt;&gt;

The new fact.

**Requirements**

- D1. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a class-based fact on the floor declared by its class's `[LivesOn<TFloor>]` attribute. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D2. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a named fact on the floor declared by the `[LivesOn<TFloor>]` attribute on its `FactKey<T>` field. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D3. `Desk.PutAsync` keeps only the latest current fact for an undescribed fact on the writing desk's floor. The fact is visible to nobody on an automatically assembled desk. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- K4. `Desk.PutAsync` records `Desk.Who` as `Fact.Author` and records the time of the decision as `Fact.CreatedAt`. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K7. `Desk.PutAsync` gives a new decision a different `Fact.Id` even when its value equals the previous decision's value. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K10. `Desk.PutAsync` throws `FocusException` when `[LivesOn<TFloor>]` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K11. `Desk.PutAsync` throws `FocusException` when a description supplied through `Scope.Declare` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-desk-putasync-b6768c0e"></a>

#### PutAsync&lt;T&gt;

Records a decision under an explicit fact key.

[Source](../../src/FocusBatyr/Desk.cs)

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| key | FactKey&lt;T?&gt; | The fact key. |
| value | T? | The decision value, including null to record an empty decision. |

**Returns:** Task&lt;Fact&lt;T?&gt;&gt;

The new fact.

**Requirements**

- D1. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a class-based fact on the floor declared by its class's `[LivesOn<TFloor>]` attribute. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D2. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a named fact on the floor declared by the `[LivesOn<TFloor>]` attribute on its `FactKey<T>` field. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- D3. `Desk.PutAsync` keeps only the latest current fact for an undescribed fact on the writing desk's floor. The fact is visible to nobody on an automatically assembled desk. — [Source](../../tests/FocusBatyr.Tests/DescriptionRequirements.cs)
- K4. `Desk.PutAsync` records `Desk.Who` as `Fact.Author` and records the time of the decision as `Fact.CreatedAt`. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K7. `Desk.PutAsync` gives a new decision a different `Fact.Id` even when its value equals the previous decision's value. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K10. `Desk.PutAsync` throws `FocusException` when `[LivesOn<TFloor>]` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)
- K11. `Desk.PutAsync` throws `FocusException` when a description supplied through `Scope.Declare` assigns a fact's home above an `[Isolated]` floor that contains the desk. — [Source](../../tests/FocusBatyr.Tests/FactRequirements.cs)

<a id="type-focusbatyr-desk-who"></a>

#### Who

Gets the specialist's name.

[Source](../../src/FocusBatyr/Desk.cs)

**Returns:** string
