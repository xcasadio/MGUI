# ADR-0054: Tab never changes a combo box value, and a value outside the list is left alone

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: request of the author of the host engine (Tab in the inspector turned "Ground" into "Water", and the combined mask "Ground, Door" into "None")

## Context

A closed `MGComboBox` that kept the keyboard handled `MoveNext` and `MovePrevious` (Tab, Shift+Tab) like the arrows and replaced its value. When the value is not one of the rows (`SelectedIndex` -1: a combined flags mask, an empty or unknown value), any adjustment key replaced it with a row.

## Decision

- Tab and Shift+Tab never change a combo box value: the control leaves them to the focus navigation. On an open list it first closes the list without committing, as Escape or a click outside does; only Submit (Enter, Space, gamepad A) or a click commits.
- On a closed list, the arrows, Home, End, Page Up and Page Down (and the gamepad directions) still change the value, except when `SelectedIndex` is -1: no key changes the value then. Up and Down (arrows, gamepad) are left unhandled, so the focus moves to the neighbour; Home, End, Page Up and Page Down are consumed.

## Consequences

- A combo box with no selection no longer selects its first row from a closed list: the list has to be opened.
- A vertical menu of combo boxes without a value can be crossed with the gamepad; consuming Up and Down would have trapped the player, who has no other way out.
- At the first or last row the key is still left unhandled, so the focus fallback applies as before.
- `MGColorPicker` and `MGColorPaletteView` also use Tab inside the control (keyboard target, highlighted swatch) without changing a value on Tab; they are unchanged.
