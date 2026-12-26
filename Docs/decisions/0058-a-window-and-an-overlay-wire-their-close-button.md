# ADR-0058: A window and an overlay wire their own close button, whatever template provides it

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the author's request that every choice window closes by its cross (2026-12-26)

## Context

The code templates `Window.Default` (also used by tool tips and context menus) and `Overlay.Default` gave their `PART_CloseButton` a command at construction. The XAML templates of the Dark theme (`Dark.Window`, `Dark.ToolTip`, `Dark.ContextMenu`, `Dark.Overlay`) declare the button without one, and a XAML template cannot express it: under that theme the cross did nothing.

## Decision

- `MGWindow` and `MGOverlay` subscribe to their close button when a template structure is attached, and unsubscribe from a replaced one. The built-in code templates no longer give the button a command.
- A click closes through `MGWindow.TryCloseWindow()` or sets `MGOverlay.IsOpen` to false.
- A command of the button that marks the click as handled keeps the decision: the owner does nothing more, so a template that closes by its own command does not close, or get asked, twice.

## Consequences

- A template only has to declare the button.
- `CommandName` set on the close button of a window (XAML `CloseButton`) now runs in place of the close: with the previous code template its own command handled the click first and the name never ran.
- A command that does not mark the click as handled is followed by the close.
- An application handler added to the button's `OnLeftClicked` that also closes runs after the window's: a second close does nothing, but a close refused by `WindowClosing` is asked twice. Such a workaround should be removed.
