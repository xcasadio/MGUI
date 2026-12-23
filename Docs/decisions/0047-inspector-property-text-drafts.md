# ADR-0047: Inspector property fields keep undo and redo within a text draft

- **Status**: Proposed
- **Date**: 2026-12-19
- **Source**: Inspector undo plan, task T1

## Context

A focused property text box captures gameplay input even after its value has been applied. A host needs to distinguish an unfinished property edit from that idle focus before routing its own history shortcuts.

## Decision

A successful user text change starts a local draft. Undoing back to the initial text does not close it. Every validation attempt, host text replacement or restoration, and unbinding clears both local history stacks and closes the draft. Property fields accept Ctrl+Shift+Z as a second local redo shortcut alongside Ctrl+Y.

`MGDesktop.IsFocusedInspectorPropertyFieldIdle` is a read-only query. It is true only for a focused editable inspector property text field with no draft, and does not change `ShouldCaptureGameplayInput()`. Inspector search and other text boxes retain their existing behavior.

## Consequences

A host can bind its history shortcuts while an idle property field retains focus, without also changing local text history. Hosts still decide whether menus and modals take priority. An idle property field can display a host value change without first losing focus.

When a host replaces the inspector tree, the focused property editor is reserved for the same row identifier and editor factory. If the row is gone or the factory changed, focus clears before that editor returns to the pool. A recycled editor must not carry keyboard focus to a different property after undo or redo.
