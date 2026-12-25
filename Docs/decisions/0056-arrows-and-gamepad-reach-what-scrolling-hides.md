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
- **Tab and Shift+Tab, automatic focus, default and restored focus, and code that sets the focus** follow the same rule as before: the last
  update of the element let it take input. `GetFocusableElements` lists the same elements in the same order.
- **Nothing that is not shown takes part**: the content of an unselected tab or an inactive overlay, a collapsed or hidden element, and
  anything inside them. This applies to every focus, keys included, and to elements that were shown a moment before.
- **A focused element out of view** (no part of it in the viewport, at the offset the viewer is heading to) keeps the focus and receives no
  key or button. Enter, Space, A, X and the Apps key only scroll it back. A text box out of view does not capture gameplay input. Arrows
  start from its place; Tab goes to the next element in view after its place.
- `GetDirectionalNavigationTargets` lists what the arrows and the gamepad can reach; `UIScreenAsset.FocusWrap` in the engine joins its ends.
- A panel that virtualizes its visual tree gives the directional moves all its children (`MGElement.GetNavigationChildren`).

## Consequences

- A menu taller than its `MGScrollViewer` is walked with the arrows or a gamepad, and scrolls.
- Tab does not reach rows out of view. Since the scroll computation is corrected, focusing the last visible row no longer jumps to the bottom,
  so in a long list Tab wraps after the rows in view. As before, an element nested inside a container that scrolled away keeps what its last
  update said, and can still be in the Tab list.
- The mouse wheel can take a focused element out of view and bring it back: the focus stays.
- Items a virtualizing list has not created are not targets; lists move their selection themselves, as before.
- `EnsureElementVisible`, used by lists, data grids and combo box drop-downs too, now scrolls the minimum. `MGTreeView.ScrollIntoView` has
  its own calculation and is unchanged.
