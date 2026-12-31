# ADR-0063: A laid out stack child that only slides is shifted instead of arranged again

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: CasaEngine `openspec/changes/update-hierarchies-row-by-row` (design D4)

## Context

An `MGStackPanel` arranges again every child whose allocated place changed, even when only its position changed. Removing the first row of a
tree view of 1,000 rows arranged the 999 following rows again, one by one, which cost about 60 ms in a CasaEngine editor hierarchy. The path
that already moves a window translates the bounds of its elements without arranging them (`MGElement.OnWindowMoved`, completed by
`MGGrid` and `MGContextMenu`).

## Decision

`MGStackPanel` shifts a child, and its content, instead of arranging it when the child keeps its size and only its position changes
(`MGElement.TryShiftLayout`), and only when the shift is proven to give the rectangles of a computation from scratch:

- every element of the subtree is of one of the listed exact types (`MGStackPanel`, `MGDockPanel`, `MGBorder`, `MGTextBlock`, `MGImage`,
  `MGRectangle`, `MGSpacer`, `MGSeparator`, `MGContentPresenter`, `MGTreeViewItem` and its triangle button), so that a subclass
  or a kind of element that keeps absolute positions is arranged;
- every element that a full pass would reach is valid;
- the desktop uses no layout transition (ADR-0011);
- no element of the subtree has a subscriber of `OnLayoutUpdated` other than itself.

`MGGrid` is not listed: the widths of its columns follow the measurements made by each arrangement, so a shifted grid could keep widths
that a computation from scratch does not give (found by random trees, seed 181 of `StackPanelShiftRandomTests`).

A shift alone does not make a removal cheap: the stack offers each following child a little more height, and the measurement cache refuses
a larger height, so every following row was measured again. `MGElement.UpdateMeasurement` keeps a measurement when the offered height and
the measured one are both unbounded (at least 1,000,000, what a scroll viewer offers), the requested height is below that, the width is the
same, the desktop uses no layout transition and the subtree holds only the listed kinds. Under a bounded height every measurement stays as
before: a text, a star-sized row or a percentage may take its size from it.

Every other case is arranged in full, as before. A shift does not raise `OnLayoutUpdated`, like a window move; `OnLayoutBoundsChanged` is
raised. A translated rectangle that is empty stays empty, for a shift as for a window move.

`InsertItem` on `MGTreeView` and `MGTreeViewItem` places a row at an index (no other public API).

## Consequences

- Removing or inserting a row in a scrolled tree costs a translation of the following rows and a walk of each to check its kinds.
- A new kind of element inside rows is arranged in full until it is added to the list, with a test that compares it to a computation from
  scratch (`MGUI.Tests/Architecture/StackPanelShiftTests`).
- A shift walks the subtree of each shifted child twice (check, then translation).
- Code that reads a position in `OnLayoutUpdated` keeps being arranged, because its subscription excludes the element from the shift.
