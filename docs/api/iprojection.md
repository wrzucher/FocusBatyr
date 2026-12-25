# IProjection&lt;T&gt;

Reads visible facts and produces rows for one display.

[Library API](index.md) · [Reference](iprojection.reference.md)

## Operations

- [ReadAsync&lt;TSource&gt;](iprojection.reference.md#type-focusbatyr-iprojection-1-readasync) — Observes a source for subsequent rows, including an absent slot.

- [ReadAllAsync&lt;TSource&gt;](iprojection.reference.md#type-focusbatyr-iprojection-1-readallasync) — Reads the current series in order. Cite individual versions when showing rows.

- [ReadManyAsync&lt;TSource&gt;](iprojection.reference.md#type-focusbatyr-iprojection-1-readmanyasync) — Reads the selected versions in order. Each row must cite the versions it uses.

- [Show](iprojection.reference.md#type-focusbatyr-iprojection-1-show) — Displays a row with all single reads so far and the cited series entries.

- [Token](iprojection.reference.md#type-focusbatyr-iprojection-1-token) — Gets the cancellation token of the viewing desk.
