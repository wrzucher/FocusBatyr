# Desk

A specialist's list of available facts and the inputs the specialist took.

[Library API](index.md) · [Reference](desk.reference.md)

## Operations

- [Cancel](desk.reference.md#type-focusbatyr-desk-cancel) — Cancels this desk.

- [GetAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-getasync) — Reads one fact on the desk and records it as an input.

- [GetAllAsync](desk.reference.md#type-focusbatyr-desk-getallasync) — Reads visible values in desk order and records the facts taken in the same order.

- [ChangesAsync](desk.reference.md#type-focusbatyr-desk-changesasync) — Streams the cards not yet taken and follows their changes within this process.

- [PutAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-putasync-7b7aa6c5) — Records a decision using the value type's fact name.

- [PutAsync&lt;T&gt;](desk.reference.md#type-focusbatyr-desk-putasync-b6768c0e) — Records a decision under an explicit fact key.

- [Id](desk.reference.md#type-focusbatyr-desk-id) — Identifies this desk for its lifetime. Each new desk gets a new ID.

- [Who](desk.reference.md#type-focusbatyr-desk-who) — Gets the specialist's name.

- [Token](desk.reference.md#type-focusbatyr-desk-token) — Gets the token canceled when this desk or its scope is canceled, or another specialist changes a taken input.
