# Desk

A specialist's list of available facts and the inputs and outputs of one call.

[Library API](index.md) · [Reference](desk.reference.md)

## Operations

- [PeekCardsAsync](desk.reference.md#type-focusbatyr-desk-peekcardsasync-282a3424) — Browses all visible cards from memory in desk order without recording inputs.

- [PeekCardsAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-peekcardsasync-8fc9b090) — Browses the rows of one display from memory without recording inputs.

- [OpenCardsAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-opencardsasync) — Loads requested inputs and browses the resulting rows without taking any.

- [Take](desk.reference.md#type-focusbatyr-desk-take) — Records a card from this desk using the exact versions originally shown.

- [GetCardAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-getcardasync) — Opens and takes a single card, loading requested inputs on demand.

- [Cancel](desk.reference.md#type-focusbatyr-desk-cancel) — Cancels this desk.

- [GetAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-getasync) — Reads one fact on the desk and records it as an input.

- [GetAllAsync](desk.reference.md#type-focusbatyr-desk-getallasync) — Reads visible values in desk order and records all observations, including empty slots.

- [ChangesAsync](desk.reference.md#type-focusbatyr-desk-changesasync) — Streams the facts not yet taken and follows their changes within this turn.

- [PutAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-putasync-7b7aa6c5) — Records a decision using the value type's fact name.

- [PutAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-putasync-b6768c0e) — Records a decision under an explicit fact key.

- [Id](desk.reference.md#type-focusbatyr-desk-id) — Identifies this desk for its lifetime. Each new desk gets a new ID.

- [Who](desk.reference.md#type-focusbatyr-desk-who) — Gets the specialist's name.

- [Token](desk.reference.md#type-focusbatyr-desk-token) — Gets the token canceled when this desk or its scope is canceled.

- [Taken](desk.reference.md#type-focusbatyr-desk-taken) — Gets the distinct versions and empty slots taken so far, in order of first use.

- [Written](desk.reference.md#type-focusbatyr-desk-written) — Gets the decisions successfully written by this desk so far.
