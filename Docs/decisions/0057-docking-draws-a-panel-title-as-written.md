# ADR-0057: Docking draws a panel title as written, never as inline formatting

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the author's approval of the behaviour change (2026-12-26), from the review of CasaEngine commit 8ee921826

## Context

`MGTextBlock` reads inline formatting codes by default (`AllowsInlineFormatting`). Every place docking shows `DockPanelNode.Title` used that default, so a title holding a code lost it on screen: a panel named `wall [b]x` showed as `wall x`, in bold. A title is often a file or asset name chosen by a user. It is also data: it is saved with the layout, and a host may compare it.

## Decision

- Every place MGUI shows a panel title draws it as written (`AllowsInlineFormatting = false`): the tab, including a replaced tab template, the auto-hide strip and drawer, the placeholders of a panel without content, the panel menus (tab list and Ctrl+Tab), and the title bar of a floating dock window.
- `DockPanelNode.Title` stays the raw string: nothing escapes or rewrites it.
- Inline formatting stays on for every other text, including `MGWindow.TitleText` of a window that is not a floating dock window.

## Consequences

- A panel title can no longer contain markup. A host that styled a tab title with a code sees the code.
- A host does not escape the names it puts in a title.
- A new place in docking that shows a title must turn inline formatting off; `DockTitlePlainTextTests` covers the existing ones.
