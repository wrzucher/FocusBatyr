# IFactStore

Appends and reads fact versions for an application.

[Library API](index.md) · [Reference](ifactstore.reference.md)

## Operations

- [SaveAsync](ifactstore.reference.md#type-focusbatyr-ifactstore-saveasync) — Appends a fact version on its home floor.

- [LatestAsync](ifactstore.reference.md#type-focusbatyr-ifactstore-latestasync) — Reads the latest saved version of a named fact on a floor.

- [AllAsync](ifactstore.reference.md#type-focusbatyr-ifactstore-allasync) — Reads all saved versions of a named fact on a floor in write order.

- [FindAsync](ifactstore.reference.md#type-focusbatyr-ifactstore-findasync) — Finds a saved fact version independently of its floor.

## Models

- [StoredFact](ifactstore.reference.md#type-focusbatyr-storedfact) — A saved fact version and the IDs and names of the inputs it took.
