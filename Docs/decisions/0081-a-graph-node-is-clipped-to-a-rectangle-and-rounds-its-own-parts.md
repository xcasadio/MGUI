# ADR-0081: A graph node is clipped to a rectangle and rounds its own parts

- **Status**: Rejected
- **Date**: 2027-01-02
- **Source**: decision of the author, 2027-01-02; the code is on the branch `perf/graph-node-header` (`2586137a`), not merged

## Context

The content of a graph node is clipped to its rounded corners through the stencil buffer.

## Proposed decision

Clip a node to a rectangle and let its header, ports panel and body round the corners they reach, keeping the former drawing at small
zooms and while the view moves.

## Why it was rejected

The pixels were right, but the solution was too complex for its gain: 0.3 to 0.5 ms for 60 nodes, on a view at rest only. The rounded
clips are to be handled for every rounded border at once (CasaEngine OpenSpec change `batch-ui-and-sprite-draws`).

The wait of 30 draws at rest that this proposal used was measured with the cost of the geometry cache locks included: it may not be needed since those locks are gone (not measured again).
