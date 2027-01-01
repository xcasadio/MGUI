# ADR-0064: A tree row can be painted as selected without being the selection

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: CasaEngine, the hierarchy of the editor shows every selected entity

## Context

`MGTreeView` holds one selected item. A host may hold several objects selected (the CasaEngine editor does, from its
viewport) and needs its tree to show all of them. Painting a row is internal to `MGTreeViewItem`.

## Decision

`MGTreeViewItem.IsExtraSelected`, set and cleared by the host, paints the row like the selected one. It changes neither
`SelectedItem`, `SelectionChanged`, keyboard navigation nor focus. The tree never writes it.

## Consequences

- The tree stays single-selection; multi-selection gestures and keyboard stay with the host.
- A change of `SelectionBackgroundBrush` or `SelectionForeground` repaints the selected and the extra selected items:
  the tree goes through all its items, which is acceptable for a change as rare as a theme change.
