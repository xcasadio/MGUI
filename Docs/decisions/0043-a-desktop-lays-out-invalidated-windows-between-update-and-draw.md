# ADR-0043: A desktop lays out its invalidated windows between update and draw

- **Status**: Proposed
- **Date**: 2026-12-12
- **Source**: this chantier: branch `chantier/layout-before-draw` from `develop` at `466b7c7a`, requested by CasaEngine (its plan `ui-layout-before-draw`, task T0.1).

## Context

- A window is laid out only in its own update: `MGWindow.BeginUpdateInternal` validates its size and position, then calls `UpdateLayout` or
  `RevalidateSizeToContent` when `!IsLayoutValid || QueueLayoutRefresh`.
- `MGElement.Draw` reads `Visibility` when it draws, but draws at the cached `LayoutBounds`.
- A host that runs its own logic after `MGDesktop.Update()` and draws next (a game screen that sets its elements from its state each frame)
  therefore draws its changes one frame late: an element shown and moved in that logic is drawn one frame at its former place, then jumps.
- `UpdateLayout` is `internal protected`. The only public way to lay a window out at once was `MGWindow.ApplySizeToContent`, which also
  changes the window's sizing rule.
- The hovered element is computed again by an update that finds the layout invalid (`MGWindow.cs`, test of `shouldUpdateHoveredElement`).

## Decision

- `MGDesktop.ValidateLayout()` (public) lays out, at once, every window whose layout is invalid: the overlay window, then the root windows,
  each with its modal window and its nested windows (the windows its update walks). It runs the same code as the update
  (`ValidateWindowSizeAndPosition`, then `UpdateLayout` or `RevalidateSizeToContent`), moved into one private method of `MGWindow`.
- It processes no input, runs no animation and changes no focus. It is meant to be called between `Update` and `Draw`.
- A window it lays out keeps a mark (`LaidOutSinceLastUpdate`, internal) that its next update reads in the test of the hovered element and
  clears: that update computes the hovered element again, as it does after a layout of its own.

## Consequences

- A host that changes elements after `Update` calls `ValidateLayout` before `Draw` and the draw shows the frame's state.
- No extra layout: a window laid out by `ValidateLayout` is valid at the next update, which does not lay it out again. With nothing invalid,
  the call is a walk of the windows and allocates nothing.
- Popups (context menu, tooltip) are not in the pass: they are placed by their own update.
- Known limit, unchanged: the hovered element is computed from `ActualLayoutBounds`, which an element's update sets. An element moved under a
  still mouse is not found by the hover test of the update that lays it out, with or without this call. Since ADR-0044, the update after it
  tests the hovered element again.
- The change is additive: a host that never calls it is unaffected.
