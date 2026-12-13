# ADR-0045: A property row shows an error message under its value

- **Status**: Accepted
- **Date**: 2026-12-13
- **Source**: CasaEngine plan `inspector-adoption-tasks.md`, decision D3 (task T0.2); branch `feature/inspector-row-errors` from `744e414b`.

## Context

- A host that edits through `MGInspector` validates values (a name that is already used, a value out of range) and needs to tell the user
  which property is wrong. The inspector only had `InvalidEditorBorderBrush` on the editor border, with no text.
- The row is a fixed line: label, splitter, value editor, reset button. Hosts cannot add a line under it without a custom row, which loses
  the value editor and the search of the property.

## Decision

- `IInspectorProperty.ErrorMessage` is a default interface member returning null, like `IsOverridden`: existing implementations are unchanged.
  Null or empty means no error. It is read again with the values, at each `RefreshValues`.
- `InspectorProperty<T>.WithErrorMessage(Func<string>)` follows the other `With*` methods.
- A property row holds a vertical stack of the label and value line, then a wrapping text block, collapsed while there is no error. The text
  starts in the value column (after the label column and the splitter) and stops before the reset column. It is plain text: inline
  formatting is off.
- `InspectorRow.Refresh` compares the message with the one shown (ordinal, by value) and sets the text and the visibility only when it
  changed, so a refresh where nothing changed allocates nothing and invalidates nothing. A change of presence or text invalidates the layout
  of that row only.
- The colour is `MGThemePropertyGridSettings.InspectorErrorColor` (no error or validation colour existed in the theme), set by the `Dark`,
  `Dark_Blue` and `Light_Gray` themes. Rows rebuilt by a new tree or by a search read the message again, so the line stays with its property.

## Consequences

- A host writes `new InspectorProperty<T>(...).WithErrorMessage(() => error)` and returns the same string instance while the error is the same,
  to keep its own delegate free of allocation.
- A property row now has a stack above its layout line; the layout line keeps the 22 px minimum height of a row, so a property without error
  measures as before.
- Only property rows show an error; custom rows, headings and headers do not.
- A row that has an error has a splitter line that stops above the error line.
