# AuthoredScope

A scope handle that supplies the author for named writes.

[Library API](index.md) · [Reference](authoredscope.reference.md)

## Operations

- [SetAsync&lt;T&gt;](authoredscope.reference.md#type-focusbatyr-authoredscope-setasync) — Writes a named fact to the current floor with the bound author and returns its new version's ID.

- [Then&lt;TFloor&gt;](authoredscope.reference.md#type-focusbatyr-authoredscope-then) — Opens a direct child floor with the same author.

- [NextAsync&lt;TFloor&gt;](authoredscope.reference.md#type-focusbatyr-authoredscope-nextasync) — Opens the next sequential child floor of the specified type with the same author.

- [At&lt;TFloor&gt;](authoredscope.reference.md#type-focusbatyr-authoredscope-at) — Returns a handle with the same author for the chain ending at the specified floor type.
