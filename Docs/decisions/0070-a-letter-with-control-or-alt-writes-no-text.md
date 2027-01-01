# ADR-0070: A letter typed with Control or Alt writes no text

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: task approved by the author on 2027-01-01 (branch `fix/ctrl-letter-in-text`)

## Context

`MGTextBox` knew the chords it acts on (Control with X, C, V, Z, Y, A and D) and inserted every other letter, so Control+S wrote an "s". Native text input sends no printable character with Control held, and the keyboard tracker then gives the character of the key. On Windows AltGr arrives as Control with the right Alt and types characters such as `@`, `€` or `ą`.

## Decision

- A text box writes nothing for a letter key (A to Z) pressed with Control and no Alt, or with the left Alt and neither Control nor the right Alt. The chords it acts on (Control with X, C, V, Z, Y, A and D) keep their role, with no Alt only.
- Control with Alt, and the right Alt alone, write as before: they can be AltGr. This holds for the letters of the chords too: AltGr+X, C, V, Z, Y, A or D writes its character and is no shortcut.
- Keys other than letters write as before.
- The repeat of a letter first pressed as such a chord writes nothing, even once the modifier is up.
- `MGDesktop.ClearKeyboardFocus()` takes the focus away at once, so a host can make the focused field apply its value before a command such as Save.

## Consequences

- A host reads its own Control chords while a text box has the focus without the letter being typed.
- A game that wanted the letter of a Control or left Alt chord in a text box no longer gets it.
- The key event is still marked as handled by the text box.
- Tests: `MGUI.Tests/Input/TextBoxCommandChordTests.cs`.
