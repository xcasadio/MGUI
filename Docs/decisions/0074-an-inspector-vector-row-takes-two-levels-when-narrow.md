# ADR-0074: An Inspector vector row takes two levels when narrow

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: CasaEngine OpenSpec change `stack-narrow-inspector-vectors` (the author chose the layout on 2027-01-01)

## Context

A vector editor of `MGInspector` puts two to four number fields in the value column. In a narrow panel each field has room for one or two characters, and a cut label is not shown as cut.

## Decision

- When an axis has no room for about five characters (the measured width of `-3.25` plus the field chrome), the vector row shows the name on top and the values below on the full width. There is no setting.
- The shape depends on widths only and always counts the vertical scroll bar, so showing the scroll bar cannot flip it back and forth.
- The row keeps its elements and their parents; only the dock side of the label changes. An edit in progress keeps its focus, text and caret.
- The splitter ends the name line in both shapes. On two levels it stands at the label column (after a longer name) and its line shows only while hovered or dragged, so the column can be dragged even when every visible row is on two levels.
- No row changes shape while a splitter is dragged; the shapes are applied at release.
- A label that does not fit ends with an ellipsis and shows the whole name in its tooltip.

## Consequences

- A stacked vector row is taller than one line and its name is not aligned with the other rows.
- On a row on two levels the splitter cannot be seen before the pointer is over it.
- The label takes a minimum width, not a preferred one: a theme may size a text block from its content, which ignores the preferred width.
- Colour and single-value rows keep their layout, except sliders (next point).
- A value editor is stacked only when it asks for a minimum width: the built-in vector editor and, since 2027-01-02, the slider editor of the CasaEngine editor (`EditorSliderValueEditor`), which asks for the room of the value label (ADR-0077), the thumb and a track of 60 pixels. The interface stays internal; the editor assembly sees it.
