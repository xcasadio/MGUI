# ADR-0051: A space at a soft wrap hangs at the end of the line

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: plan [wrapped-space-at-line-head-tasks.md](../Tasks/wrapped-space-at-line-head-tasks.md), approved and launched by the author on 2026-12-23; branch `fix/wrapped-space-at-line-head` from `284a466b`.

## Context

- Three layouts wrap text and must give the same lines: `MGTextLine.ParseLines` (the reference of the differential tests), `PlainTextLayout` and `FormattedTextLayout`. A space and a hyphen are each a word of their own; a tab is not a delimiter, it belongs to the word around it.
- When a space no longer fits at the end of a line, the line is closed before it, and the space, which fits on a line alone, opens the next line (`MGTextLine.cs:444-473`, `PlainTextLayout.cs:230-253`, `FormattedTextLayout.cs:321-344`). When the next word fits with it, that line is drawn one space to the right. Only a line made of a single space is removed, and only with `IgnoreEmptySpaceLines`.
- The lines feed the drawing (aligned by the line width), the caret and selection geometry of `MGTextBox` (`TextRenderInfo`, one entry of the original index table per character, ADR-0037), and `MaxVisibleCharacters` and `TextProgress`, which count the characters of the drawn pieces (ADR-0050).

How modern engines do it: Unity TextMeshPro hangs or drops the whitespace at a soft wrap; Godot's text server trims it at the break. Neither draws it at the head of the next line.

## Decision

- At a soft wrap, a space that does not fit on a line that already holds something other than spaces (a character or an image) stays at the end of that line: it hangs. Every following space hangs too, and the line is closed before the next word, image or `[space=n]`.
- Hanging spaces do not count in the width of the line (alignment, measure of the block); the height of the line is unchanged.
- The three layouts do the same thing.
- Not changed: explicit line breaks; the spaces of a line made only of spaces (the leading spaces of a paragraph, which still indent it, and still wrap as before); spaces inside a line, and a space that fits at the end of a line, which counts in its width as before; `[space=n]`, which is an image run, not a space; tabs, which are not word delimiters.
- Hang rather than drop: a hanging space stays a character of a line, so every character of the text is still in exactly one line. The original index table keeps one entry per character, the n-th character drawn under `MaxVisibleCharacters` or `TextProgress` is still the n-th character of the text, and the caret of a text box has a place after the space (the end of the line it hangs on) and the selection covers it. A dropped space would leave the lines: no caret position, and the count of drawn characters would fall one behind the text at every dropped space.

## Consequences

- No soft-wrapped line starts with a space that the text had before its first word.
- A line of a single space that `IgnoreEmptySpaceLines` removed after a line full of text (for example "Hello World" five characters wide) is no longer made: the space hangs on the first line instead.
- The caret after a hanging space is drawn at the end of the line it hangs on, which may be past the width of the line by up to the width of the spaces.
- Known limit: a background or an underline set on a hanging space is drawn over the width of that space, past the end of the line.
