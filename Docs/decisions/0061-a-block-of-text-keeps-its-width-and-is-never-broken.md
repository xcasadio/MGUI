# ADR-0061: A block of text keeps its width and is never broken

- **Status**: Proposed
- **Date**: 2026-12-29
- **Source**: CasaEngine change `add-placed-dialogue-boxes` (decision D10, agreed by the author on 2026-12-27); branch `feat/inline-text-block` from `4e33c324`.

## Context

- A text that shows a changing number (a clock, a score) moves when the number changes width: the words after it shift, and a line can break elsewhere. In a proportional font this happens at every digit.
- Nothing in the formatted text keeps a place for it. `[space=n]` (ADR-0052) is an image: it is never linked to the word beside it, so a comma after it can open the next line. A no-break space links two words, but its width depends on the font.
- Tags are read by two readers that must give the same runs, and laid out by two layouts that must give the same lines (`MGTextLine.ParseLines` and `FormattedTextLayout`).

How modern engines do it: Unity TextMeshPro has `<mspace=n>` (every character as wide) and `<nobr>`; CSS has `inline-block` with a `min-width` and `text-align: right`. The block below is the second model, in one tag.

## Decision

`[block=n]text[/block]`, n a whole number from 1 to 9999 layout pixels, as `[space=n]`.

- **Run**: an ordinary `MGTextRunText` with a `BlockWidth` (0 for any other text). It takes the bold, the colors, the tooltip and the action in force.
- **Width**: n, or the width of the text when it is wider. Nothing is cut. The text after the block starts at the same place for every content that fits.
- **Alignment**: the text is on the right of the block. The background, the underline, the tooltip and the action cover the whole block, so they do not move either.
- **Lines**: the block is one word, never broken, whatever its characters are. It is linked to the text it touches as two texts with no space between them are. When the words that touch each other are wider than a line, the block still takes with it the words after it if a line holds them all. No hyphen is put beside a block, where it would read as a sign. A block wider than a line has its own line and overflows.
- **Visible characters**: it counts as one for `MaxVisibleCharacters` and `TextProgress`, drawn whole or not at all.
- **Content**: text with the usual escapes (`\[`). No tag is read in it. It may be empty.
- **Malformed**: any other value, no closing tag, or a line break before it, and the tags are text (ADR-0030). A `[/block]` that closes nothing is text.

## Consequences

- A text can show a value that changes at every frame without moving anything else, and without allocation once the buffers have grown.
- A text that held a literal `[block=5]x[/block]` now shows a block. It is written `\[block=5]x[/block]`.
- `[block=n]` has one alignment. Another one can be a second value of the tag.
- Limit: when the words that touch each other are wider than a line and the block alone nearly fills it, the text after the block goes to the next line.
