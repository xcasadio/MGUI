# ADR-0051: A space at a soft wrap hangs at the end of the line

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: plan [wrapped-space-at-line-head-tasks.md](../Tasks/wrapped-space-at-line-head-tasks.md), approved and launched by the author on 2026-12-23, frozen journal and coverage answers of the author on 2026-12-23 (« recommandations OK »); branch `fix/wrapped-space-at-line-head` from `284a466b`.

## Context

- Three layouts wrap text and must give the same lines: `MGTextLine.ParseLines` (the reference of the differential tests), `PlainTextLayout` and `FormattedTextLayout`. A space and a hyphen are each a word of their own; a tab is not a delimiter, it belongs to the word around it.
- When a space no longer fits at the end of a line, the line is closed before it, and the space, which fits on a line alone, opens the next line (`MGTextLine.cs:444-473`, `PlainTextLayout.cs:230-253`, `FormattedTextLayout.cs:321-344`). When the next word fits with it, that line is drawn one space to the right. Only a line made of a single space is removed, and only with `IgnoreEmptySpaceLines`.
- The lines feed the drawing (aligned by the line width), the caret and selection geometry of `MGTextBox` (`TextRenderInfo`, one entry of the original index table per character, ADR-0037), and `MaxVisibleCharacters` and `TextProgress`, which count the characters of the drawn pieces (ADR-0050).

How modern engines do it: Unity TextMeshPro hangs or drops the whitespace at a soft wrap; Godot's text server trims it at the break. Neither draws it at the head of the next line.

## Decision

- At a soft wrap, a space that does not fit on a line that already holds something other than spaces (a character or an image) stays at the end of that line: it hangs. Every following space hangs too, and the line is closed before the next word, image or `[space=n]`.
- Hanging spaces do not count in the width of the line (alignment, measure of the block); the height of the line is unchanged.
- The three layouts do the same thing.
- The frozen caret geometry of `TextBoxCaretGeometryFrozen` is captured again with this behaviour (author, 2026-12-23): 50 of its 376 entries change, 45 where a wrapped line started with a space or a line of one space was ignored, and 5 where only the height of the block changes. The coverage test keeps its requirement of an ignored line of one space; a scenario made only of spaces, followed by a word wider than a line, is added to the corpus to keep that case covered (author, 2026-12-23).
- Not changed: explicit line breaks; the spaces of a line made only of spaces (the leading spaces of a paragraph, which still indent it, and still wrap as before); spaces inside a line, and a space that fits at the end of a line, which counts in its width as before; `[space=n]`, which is an image run, not a space; tabs, which are not word delimiters.
- Hang rather than drop: a hanging space stays a character of a line, so every character of the text is still in exactly one line. The original index table keeps one entry per character, the n-th character drawn under `MaxVisibleCharacters` or `TextProgress` is still the n-th character of the text, and the caret of a text box has a place after the space (the end of the line it hangs on) and the selection covers it. A dropped space would leave the lines: no caret position, and the count of drawn characters would fall one behind the text at every dropped space.

## Consequences

- No soft-wrapped line starts with a space that the text had before its first word.
- A line of a single space that `IgnoreEmptySpaceLines` removed after a line full of text (for example "Hello World" five characters wide) is no longer made: the space hangs on the first line instead.
- The caret after a hanging space is drawn at the end of the line it hangs on, which may be past the width of the line by up to the width of the spaces.
- Following lines can reflow: a line that no longer starts with a space can take more of the next words, so a wrapped text may have one line fewer.
- An ignored line of one space still exists, but only among lines made only of spaces (the leading spaces of a paragraph wider than a line).
- Known limit: a background or an underline set on a hanging space is drawn over the width of that space, past the end of the line.
