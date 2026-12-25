# ADR-0056: What the scrolling of a ScrollViewer hides stays a navigation target

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: review of the Inspector arrows, rows still jumped over when it scrolls. The choice between this rule and keeping
  ADR-0014 untouched was made by the agent, the question being unanswered; the author can still refuse it.

## Context

`MGScrollViewer` computed the place of a descendant by adding the position of every parent to bounds that are already absolute, so
focusing a row in view scrolled to the bottom. With that corrected, a walk stopped at the last visible row: an element outside the viewport
is not updated, so it could not take focus, and `MGInspector` and `MGPropertyGrid` leave such rows out of their visual tree. The overshoot
was the only way down. The same applied to a gamepad menu taller than its `MGScrollViewer`.

## Decision

An element that only the scrolling of an `MGScrollViewer` hides is eligible for keyboard focus and navigation (it extends ADR-0014):

- Tab walks the whole content, out of view rows included.
- Going up or down from the content of a viewer that scrolls, that content is searched first, out of view elements included, then the
  content of the viewer around it. When nothing is left, and in every other move, only elements in view are considered.
- A target is placed where its viewer is scrolled to, not where it was last drawn.
- Focus scrolls only as far as needed, and not at all for an element in view.
- The automatic focus of a window still picks among the elements in view.
- A panel that virtualizes its visual tree gives navigation all its children (`MGElement.GetNavigationChildren`).

## Consequences

- A menu taller than its `MGScrollViewer` is walked with the arrows or a gamepad, and scrolls.
- Tab in a scrolling screen reaches the rows out of view, where it used to stop at the visible ones and wrap.
- A focused element scrolled away with the mouse wheel keeps the focus (it lost it before). It receives no key while out of view; an arrow
  or Tab starts from its place and brings the target into view.
- Items a virtualizing list has not created are still not targets; lists move their selection themselves, as before.
- `EnsureElementVisible`, used by lists, data grids and combo box drop-downs too, now scrolls the minimum. `MGTreeView.ScrollIntoView` has
  its own calculation and is unchanged.
