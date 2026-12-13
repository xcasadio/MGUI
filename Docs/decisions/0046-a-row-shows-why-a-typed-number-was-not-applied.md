# ADR-0046: A row shows why a typed number was not applied

- **Status**: Proposed
- **Date**: 2026-12-13
- **Source**: CasaEngine plan `inspector-open-points-tasks.md`, decision D2 (task T1.1); branch `feature/inspector-input-error` from `b0101ebd`.

## Context

- `InspectorNumberEditor<T>` and `InspectorVectorEditor<T>` refuse a text that does not parse as a number: the field shows the value again,
  and nothing tells the user why the text went away.
- ADR-0045 gave a property row an error line, filled from the property. The host does not know about a refused text, and it does not
  refresh the inspector after one, since no value changed.

## Decision

- `IInspectorValueEditor.InputErrorMessage` is a default interface member returning null: existing editors are unchanged.
- `InspectorValueEditor<T>` holds it. A number or vector editor sets "'<text>' is not a number." when it refuses a text; the next applied value
  (`Commit`, or a multi-target axis update), `Bind` and `Unbind` clear it.
- The editor tells the row that shows it at once, through an internal callback the row sets when it binds the editor and clears before it
  returns the editor to the pool. The row does not wait for `RefreshValues`.
- The error line shows the property's error first, then the input error, one per line. The text is formatted only when one of them changes.

## Consequences

- A refused text shows its message under the row immediately, with the colour of ADR-0045.
- The message is formatted on a user commit only; a refresh where nothing changed still allocates nothing.
- Typing the shown value again does not clear the message: the field commits nothing when the text equals the shown value.
- A host editor that derives from `InspectorValueEditor<T>` can use `SetUnreadableNumberError` and `ClearInputErrorMessage`.
