# ADR-0072: A nested drop target keeps the drop

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: CasaEngine Content Browser, a drop on a folder of the tree went to the root folder

## Context

An element is updated after its children, so on a mouse move `MGElement.OnDragMovedInside` calls `DragDropManager.NotifyDragOver` for a child first and then for each ancestor that has `AllowDrop`. Each call took the target, so the outermost ancestor received the drop: a folder node of a tree lost it to the root node that contains it.

## Decision

`DragDropManager.NotifyDragOver` ignores an element that contains the current drop target, while that target is displayed and under the pointer. The inner target gives the target up when the pointer leaves it (`NotifyDragLeave`).

## Consequences

- Drop targets can be nested (tree items, cards inside a list): the innermost one under the pointer is highlighted and receives the drop.
- An ancestor receives no `DragEnter` or `DragOver` while a descendant target is under the pointer.
- A target moved from under a pointer that does not move (scroll, rebuilt view) raises no leave. The next move gives the target to what is under the pointer; a release with no move drops nothing.
