# ADR-0080: A color field can preview the colour while it is chosen

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: this chantier: CasaEngine change `read-decimal-comma-and-own-press`, behaviour accepted by the author

## Context

The popup of `MGColorField` keeps the choice to itself until Enter commits it, cancels it on a release outside, and `MGColorPicker` draws neither an OK nor a Cancel button. With a mouse only, a colour could therefore not be kept, and it was not seen on the object while being chosen. The popup also had a fixed height of 220, less than the picker needs with all its rows. MGUI is also used by games, so the default behaviour and the public API must not break.

## Decision

- `MGColorField.PreviewWhileEditing` and `MGColorPickerPopup.PreviewWhileEditing` are new, additive and false by default.
- When true: `Value` follows the picker while the popup is open; a release outside commits; a cancel (Escape) restores the value the field had when the popup opened, unset and mixed states included; a choice that ends on the colour it started from restores it too. Value changes are made before `PopupClosed` is raised.
- A drag that starts on a control of the popup and ends outside it does not close the popup.
- `InspectorColorEditor` keeps an open pick when it is unbound from its property.
- For every popup: `PopupWidth` and `PopupHeight` are the smallest size, and the window grows to its content.

## Consequences

A host with an undo history groups the changes between `PopupOpened` and `PopupClosed`, and drops the group when the value at the end is the one at the start. Games keep the previous behaviour. Alternatives not taken: OK and Cancel buttons in the picker (more clicks, and a change of look for every game), and changing the default behaviour.
