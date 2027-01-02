# ADR-0078: A graph host supplies its type rule and its history

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: this chantier: CasaEngine OpenSpec change `add-material-graph`, design D11, approved by the author on 2027-01-01

## Context

`MGGraphView` decided connections with a rule built into four classes, kept an undo stack that could not be replaced, refused a second wire on a single input and had no command for a node property. A host that edits a document of its own (the CasaEngine material graph) needs types that depend on the whole graph, and one Ctrl+Z history shared with its editor.

## Decision

- `GraphDocument.Compatibility` holds the rule; the host overrides `GraphTypeCompatibilityService.AreTypesCompatible(document, source, target)`.
- `GraphCommandStack` has virtual members and `MGGraphView.Commands` can be assigned.
- `MGGraphView.ReplaceSingleInputConnections`, off by default, makes a wire dropped on an occupied single input replace the old one in one batch.
- `SetNodePropertyCommand` is the undoable change of a node property.
- A node marked with `MGGraphView.PermanentNodeMetadataKey` is neither deleted nor copied.
- Undoing a disconnection puts the wire back without validating it again.

## Consequences

Without these settings the control behaves as before, except the last point. A host rule is also asked about nodes that are not in the document yet, and must accept that.

## Alternatives considered

- A separate history interface: it would have changed the type of the public `Commands` property.
- A result node protected by the host, by undoing a deletion after the fact: the rest of a multiple selection would have been lost with it.
