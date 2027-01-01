# ADR-0068: A host can take a named element out of a parsed document

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: a host that builds its own rows from an element its document declares, without a list control; branch `feat/take-parsed-element` from `bcee0583`.

## Context

- `ListBox.ItemTemplate` and `ComboBox.DropdownItemTemplate` copy an element of the document for each item. A host that creates its rows itself, in a plain panel, had no such way: it built them in code, where the styles of the document do not reach, since they are resolved when the document is parsed.
- `ContentTemplate` is public and copies any parsed element. What was missing is to get that element, and to keep it out of the window: `Element.GetChildren`, `Bindings` and `ResourceReferences` are not public.
- A built element cannot be copied, so the element has to be taken before the window is built.

## Decision

- `Element.TryTakeDescendant(name, out element, out parent)` removes the first descendant with that name from the parsed tree and gives it with what held it. It keeps the styles of the document. The caller clears its name before copying it: a window refuses two elements of the same name (ADR-0013).
- It takes a child of a panel or the content of a control. An element held otherwise, such as a header or a part of a control, is not taken: removing it could break what holds it.
- `Element.GetDescendants()` and `Element.IsSetByBindingOrResource(propertyName)` let the host check the element first: a name inside it, or a property whose value may change later.

## Consequences

- The document stays an ordinary one: an editor shows the element where it is declared.
- The host parses with `XAMLParser.ParseWindowDefinition`, takes the element, then calls `Window.ToElement`, the two steps of `XAMLParser.LoadRootWindow`.
- Nothing changes for the documents and the hosts that do not use it.
