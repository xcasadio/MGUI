# ADR-0050: A text block draws a whole number of characters, and a fixed space

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: CasaEngine change `add-world-anchored-dialogue-and-screen-input-policy` (points Q1 (a) and Q2 (a), approved by the author on 2026-12-23); plan [text-visible-characters-tasks.md](../Tasks/text-visible-characters-tasks.md); branch `feature/text-visible-characters` from `fc6d7128`.

## Context

- `MGTextBlock` lays its whole text out once, then `DrawSelf` stops drawing after `RemainingCharacters`, computed as `(int)(TextProgress * NumCharacters)`. `TextProgress` is a fraction: a host that wants exactly n characters cannot be sure to get n, since `n / N * N` may round down to `n - 1`.
- `NumCharacters` counts the characters of the text runs: neither the tags, nor the line breaks, nor the images.
- The formatted text has no tag for a horizontal space of a fixed width. Tags are read by two pipelines that must give the same runs: the allocation-free `FormattedTextScanner`, and the legacy `FTTokenizer`, `FTParser` and `MGTextRun.ParseRuns`.

How modern engines do it: Unity TextMeshPro has `TMP_Text.maxVisibleCharacters` (a whole number, the layout unchanged) and a `<space=n>` tag; Godot `RichTextLabel.visible_characters` is a whole number too.

## Decision

- `MGTextBlock.MaxVisibleCharacters` (`int?`, null by default): when set, at most that many characters are drawn, through the same truncation as `TextProgress`; with both set, the smaller count wins. A negative value draws none. It changes only the drawing: no layout, no measure is invalidated. A limit of 0 or less on a text that has characters draws nothing at all, not even an image before the first character; a limit that covers every character draws the whole text, images after the last character included, exactly as no limit does. A run that the limit cuts is drawn from a slice of its text, never a new string, on every drawing path (the legacy loop over `Lines` included). `TextProgress` keeps its own behaviour.
- `[space=n]`, n a whole number from 1 to 9999, adds a horizontal space of n layout pixels, the unit of an image width. It is an image run with no texture and no height, so it is measured, wrapped and drawn (as nothing) like an image, counts no character, and carries the tooltip and the action in force. It has no closing tag. Any other value (0, a sign, a decimal, more than four digits) is not a tag and is read as text, as every malformed tag is (ADR-0030). Both pipelines read it.

## Consequences

- A host reveals a text one character at a time, exactly, with no word jumping to the next line.
- A space can pad a text without a font character of that width.
- `MGTextRunImage.SourceName` may be null: such a run draws nothing.
