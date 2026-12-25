# ADR-0056: Arrows and the gamepad reach what the scrolling of a ScrollViewer hides

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: review of the Inspector arrows, rows still jumped over when it scrolls; the author chose the limited version
  (arrows and gamepad only, Tab unchanged).

## Context

`MGScrollViewer` computed the place of a descendant by adding the position of every parent to bounds that are already absolute, so
focusing a row in view scrolled to the bottom. With that corrected, a walk stopped at the last visible row: an element outside the viewport
is not updated, so it could not take focus, and `MGInspector` and `MGPropertyGrid` leave such rows out of their visual tree. An element that
is no longer updated also kept what its last update said, so a button of an unselected tab could keep the focus and be activated.

## Decision

- **Arrow keys and the gamepad** (`NavigateTo`, explicit neighbors included) may move to an element that only the scrolling of an
  `MGScrollViewer` hides, and the focus scrolls it into view by the least. Going up or down from the content of a viewer that scrolls, that
  content is searched first, then the content of the viewer around it. An element that a container cuts away is not reached.
- **Tab and Shift+Tab** are what they were, apart from the next point: the same elements (those whose last update let them take input), the same order, and the
  former scrolling, computed by adding the position of every parent to bounds that are already absolute. Only a focus asked for by a
  directional move, and the press that brings a hidden focus back, scroll by the corrected computation. Automatic focus, default and
  restored focus and code that sets the focus follow Tab; `EnsureElementVisible`, used by lists, grids and combo box drop-downs, is
  unchanged.
- **Nothing that is not shown takes part**: the content of an unselected tab or an inactive overlay, a collapsed or hidden element, and
  anything inside them. This applies to every focus, keys included, and to elements that were shown a moment before.
- **A focused element out of view** (no part of it in the viewport, at the offset the viewer is heading to) keeps the focus and receives no
  key or button. Enter, Space, A, X and the Apps key only scroll it back. A text box out of view does not capture gameplay input. Arrows
  start from its place. Tab starts from it too, not from the hovered element: it is not in the Tab list, so Tab goes to the first element
  of the list and Shift+Tab to the last.
- **The game reads the keyboard again** once the focus is scrolled out of view (`MGDesktop.IsKeyboardFocusCapturingInput`, read by the
  engine), so that one key never serves both: the interface keeps it on a frame where it acted on a navigation input, and as long as the
  scrolling the focus change itself asked for has left the focused element out of view (the former Tab computation can do that), until that
  element is seen.
- `GetDirectionalNavigationTargets` lists what the arrows and the gamepad can reach; `UIScreenAsset.FocusWrap` in the engine joins its ends.
- A panel that virtualizes its visual tree gives the directional moves all its children (`MGElement.GetNavigationChildren`).

## Consequences

- A menu taller than its `MGScrollViewer` is walked with the arrows or a gamepad, and scrolls.
- Tab keeps its former defect: in an Inspector that scrolls it jumps over rows at the top, and in a list whose rows sit directly in the
  content it does not go past the rows in view. As before, an element nested inside a container that scrolled away keeps what its last
  update said, and can still be in the Tab list.
- The mouse wheel can take a focused element out of view and bring it back: the focus stays. This differs from before, where the focus was
  dropped, so the next Tab no longer starts from the hovered element.
- After a focus change that hid its own target, the focus is kept (it was dropped before), so the Tab order differs from before in that case.
  The letters typed then reach neither the game nor the hidden field.
- A wheel movement that does not bring such an element back into view leaves the keyboard with the interface.
- Items a virtualizing list has not created are not targets; lists move their selection themselves, as before.
- `MGTreeView.ScrollIntoView` has its own computation and is unchanged.
