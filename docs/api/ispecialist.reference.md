# ISpecialist reference

[Library API](index.md) · [Overview](ispecialist.md)

## Operations

<a id="type-focusbatyr-ispecialist"></a>

### ISpecialist

The code, model, or person who makes decisions at a desk.

**Remarks**

The application or FlowBatyr invokes this contract. FocusBatyr never invokes it.

<a id="type-focusbatyr-ispecialist-decideasync"></a>

#### DecideAsync

Uses the supplied desk to record any number of decisions.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| desk | Desk | The specialist's desk, including its cancellation token. |

**Returns:** Task

A task that completes when the specialist has finished.

**Requirements**

- T1. An `ISpecialist.DecideAsync` given only its desk can put several decisions. Each records `Desk.Who` as the author and the inputs the specialist took.
