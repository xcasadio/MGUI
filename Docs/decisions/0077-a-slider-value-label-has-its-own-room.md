# ADR-0077: A slider value label has its own room beside the track

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: this chantier: inspector sliders, colors and curves (author request: the value must always be readable)

## Context

`MGSlider` drew its value label (`ShowValueLabel`) centered over the track. The thumb is drawn over the label, so it hid part of the number,
most visibly in a narrow Inspector.

## Decision

The label takes its own room: on the right of a horizontal slider, under a vertical one. The room is measured from the longer of the formatted
minimum and maximum, every digit counted as an 8, so the track keeps its length while the value changes.

## Consequences

- A slider that shows its value is wider (horizontal) or taller (vertical) at its natural size, and its track is shorter at a given size.
- No public API change. A slider without a value label is drawn as before.
- The value is written in the text colour of the theme, not a fixed white.
- When the room of the label leaves no track, a click or a drag changes nothing; the keyboard still does.
- A minimum greater than the maximum (the two set one after the other) is a transient state: the value is kept, no tick is drawn, the thumb stands in the middle and input writes nothing.
- A value whose text is wider than both bounds (possible with an `R` or `G` format) overlaps the end of the track.
