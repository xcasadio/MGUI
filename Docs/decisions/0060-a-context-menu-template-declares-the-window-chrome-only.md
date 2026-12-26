# ADR-0060: A context menu template declares the window chrome only, the menu owns its scroll viewer and items panel

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the author's approval (2026-12-26) of the defect found by the PSX audio removal report

## Context

Changing the theme of a desktop from `Dark` to `Dark_Blue` or `Light_Gray` while a context menu existed threw: `ContextMenu.Default` missing `PART_ScrollViewer`. `MGContextMenu` builds its scroll viewer and items panel in its constructor and never replaces them. `Dark.ContextMenu` declared both in its structure, so leaving that theme released the part names with the structure, and `ContextMenu.Default`, which has no structure, provided none. Under `Dark`, the scroll viewer and panel of the template were instantiated and never used.

## Decision

- `Dark.ContextMenu` declares the window chrome only. The scroll viewer and items panel are parts of the menu itself.
- The menu requires these two parts once it has built them: its base constructor applies a first template before that.

## Consequences

- A theme change between any built-in themes keeps the entries of a context menu.
- A custom template of a context menu must not declare `PART_ScrollViewer` or `PART_ItemsPanel`: the menu would not use them, and a later change of template would throw as before.
