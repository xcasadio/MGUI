# ADR-0059: A window carries what was put on its title bar to the parts of a new template

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the author's approval (2026-12-26), from the review of MGUI 93c1dd45 and de3c3af2

## Context

A theme change that swaps a window's template (Dark_Blue and Dark) builds a new title bar, title text and close button. The title disappeared: the new block had no text and the `TitleText` setter saw the value as already set. Content added to the title bar (a XAML `Window.TitleBar`), and content, commands and settings put on the title text and close button, stayed on the discarded parts. Only values tracked by the resolved value store are carried (`CarryOwnerValuesToRebuiltParts`).

## Decision

`MGWindow` records what the template gave the parts when they are new. When a theme change replaces them, it writes the title on the new block and moves what differs from the record: visibility, text alignment, font size and inline formatting of the title text; visibility, content, `Command` and `CommandName` of the close button; the elements added to the title bar. A theme change that keeps the parts may change these values too: once the whole subtree has taken the theme, the record follows a value that still equalled it before the change, so a template value changed by a theme is not taken for one of the application.

## Consequences

- Template values stay those of the new template; only what the window or the application changed follows.
- A value set to the same value the old template had cannot be told apart and takes the new template's.
- Other properties set on these parts (bold, wrapping, spacing and so on) are still lost, as for any part outside the value store. Overlays are not covered.
