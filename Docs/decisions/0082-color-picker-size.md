# ADR-0082: A color picker popup can be resized, and a color code can be typed in the field

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: author request in CasaEngine, change `read-decimal-comma-and-own-press`

## Context

The popup of `MGColorField` had a resize grip, but `MGColorPicker` has fixed sizes: a larger window only added empty room. The saturation and value square is drawn one rectangle per 4 pixel cell (1967 draw calls for a whole desktop frame with a 160 pixel square, 6927 with a 320 pixel one, in a headless measurement), so a square that grows cannot be drawn that way. MGUI is also used by games: the default behaviour must not change.

## Decision

All additions are off by default.

- `MGColorPicker.FillsAvailableSpace`: the picker takes the room it is given; `SaturationValueSize` is the smallest side of the square. The square is two gradient quadrilaterals, the hue slider six, the alpha slider one. The same headless frame makes 217 draw calls at 160 and at 320 pixels, and allocates nothing.
- `MGColorPickerPopup.CanResizePicker`, `PreferredSize`, `PopupOpening` and `ResizeRoom`: the window is no smaller than its content, stays on the screen, opens at the preferred size, and leaves the asked width free on its right so that its corner can be dragged outwards.
- A drag of the resize grip is never a click outside, also when the window has shrunk from under its press.

- `MGColorField.IsTextEditable`: a click on the text of the field edits it in a text box (the swatch still opens the picker). Enter or leaving the box applies, Escape drops. Accepted: 3, 4, 6 or 8 hexadecimal digits with or without `#`, and the function and vector forms of `ColorParser`. A code without an alpha keeps the alpha; a hexadecimal code typed on a color above 1 keeps its intensity (the code is multiplied by the largest channel). Only `rgba` and `Vector4` say the alpha among the function forms. A negative or non-finite channel is refused. While the value is mixed, nothing is taken from the color last shown. A refused code stays in the box, outlined in red, and changes nothing. `InspectorColorEditor.CommitPendingEdit` applies or drops a code being typed. One applied code is one `ValueChanged`.

MGUI keeps no size: the host reads the window and gives it back in `PopupOpening`.

## Consequences

The other sliders (intensity, temperature) and the checkerboard under the alpha slider still draw a number of rectangles that grows with the width. With a translucent picker the two gradients of the square are not exactly the opaque picture faded. Alternatives not taken: a texture for the square (to create and keep per hue), and scaling the whole window (blurred text, thicker thumbs).
