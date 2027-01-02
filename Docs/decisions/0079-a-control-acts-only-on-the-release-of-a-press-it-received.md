# ADR-0079: A control acts only on the release of a press it received

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: this chantier: CasaEngine OpenSpec change `read-decimal-comma-and-own-press` (the author asked to fix the drag started elsewhere)

## Context

A left button released over a slider, a combo box, a colour field, a colour palette, a progress button or a list box acted on it, wherever the button had gone down: the end of a splitter drag wrote a value. Comparing the press position with the bounds of the control at release time is not enough: a control that grows during the drag, or a part of it hidden by a scroll, covers a press it never received.

## Decision

Such a control keeps the time of the press it receives (`BaseMousePressedEventArgs.PressedAt`) and acts on a release only when `PressedArgs.PressedAt` of the release is that time. A control receives a press on its visible, uncovered part only. The combo box keeps one press for its header and one for the items of its dropdown, a slider keeps a press on its track only, a list box a press on an item.

## Consequences

- A drag from elsewhere does nothing, including from the scroll bar or the header of an open dropdown.
- A press released on another item of the same list, swatch of the same palette or place of the same track still acts there.
- The press object itself is not kept: the tracker reuses it from one press to the next.
- Other release handlers (dock tabs, auto hide strip, grid sharing, text links) are not covered.
