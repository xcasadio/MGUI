# ADR-0075: The Inspector rounds numbers at rest and fits its label column on a double click

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: this chantier: CasaEngine OpenSpec change `fit-inspector-column-and-round-numbers`, approved by the author

## Context

A number editor of `MGInspector` showed `float.ToString()`: `45.000004`, `4.999999`, `-6.1237245`, in fields a few characters wide. The label column could only be set by dragging the splitter.

## Decision

- **Display only.** A number of a fractional type is rounded at rest to six significant digits (`G6`); from 100000 to under 1e9 the whole part is kept (`0.#`), so no exponent and no lost unit. Integers are unchanged. A value that is not zero never shows as `0`.
- **Whole under the focus.** While a field has the keyboard it shows the whole value, and that text is the reference a commit compares with. Leaving the field without typing writes nothing. A caret put at the end by a click stays at the end.
- **Double click on the splitter.** `LabelColumnWidth` takes the width of the longest name among the expanded and filtered rows, scrolled into view or not, that keep the name beside the value at that width. Category titles and rows without a value column do not count; with no such row nothing changes. The existing bounds apply and `LabelColumnWidthChanged` lets the host save it. Dragging is unchanged.
- The rule is internal. `CasaEngine.Editor` is added to `InternalsVisibleTo` so that its optional number box applies the same rule without a new public API.

## Consequences

- A rounded text is never parsed back. A host or a test that reads the text of a field at rest reads the rounded one.
- A typed value with more than six digits is kept as typed in the data and shown rounded once the field is left.
- The names of rows far below the view widen the column, and a wider column can put vector rows on two levels (ADR-0074).
- Read-only text editors, slider labels and editors outside `MGInspector` are not concerned.
- An editor assembly that sees the internals must repeat `protected internal` when it overrides such a member of `MGElement`.
