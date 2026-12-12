# ADR-0044: The hovered element is tested again after a layout

- **Status**: Proposed
- **Date**: 2026-12-12
- **Source**: this chantier: branch `chantier/hover-after-layout` from `develop` at `4f1b760c`, requested by CasaEngine (its plan `ui-hover-and-layout-at-draw`, task T1.1). Follows the known limit of ADR-0043.

## Context

- `MGWindow.BeginUpdateInternal` lays the window out when its layout is invalid, then tests the hovered element
  (`GetTopmostHoveredElement`) when the mouse moved, the layout was invalid, or another listed event happened.
- The hit test reads `ActualLayoutBounds` (`MGElement.ContainsUnscaledInputPoint`), which only `MGElement.Update` writes, after the
  window's layout. The test made by the update that lays the window out (or the first update after `MGDesktop.ValidateLayout`) therefore
  reads the bounds of the update before: the elements' former places.
- At the next update the mouse has not moved and the layout is valid, so nothing tests the hovered element again. An element moved under a
  still mouse was hovered only at the next mouse move, and an element moved away stayed hovered.

## Decision

- A window remembers that the hover test of its update ran on bounds a layout had made out of date: the update laid the window out, or
  `ValidateLayout` had laid it out before the update (`_RefreshHoveredElementAfterLayout`, private).
- Its next update tests the hovered element again, on the bounds the elements' update wrote after the layout, then clears the mark unless
  that update laid the window out again.
- This is the deferred mouse synchronization of WPF after a layout pass
  (https://learn.microsoft.com/dotnet/api/system.windows.input.mouse.synchronize).

## Consequences

- An element moved under a still mouse by a layout is hovered at the update that follows the layout's update, one frame later, without a
  mouse move; an element moved away stops being hovered at that update.
- A window that is not laid out does not test its hovered element again: the cost is one more hit test per layout, no allocation.
- Unchanged: an element moved without a layout of its window (render transform, scrolling) is still tested only on the listed events.
