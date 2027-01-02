# ADR-0076: An element keeps its rounded geometry, and the shared geometry cache is bounded

- **Status**: Accepted
- **Date**: 2027-01-02
- **Source**: this chantier: CasaEngine `openspec/changes/add-material-graph/tasks.md`, task 3.0 (the author's answer to point O1)

## Context

A `MGGraphView` with 30 or 60 nodes at rest allocated 119 776 and 238 576 bytes per draw in the CasaEngine editor. An element with rounded corners built the mesh inside its border (`MGBoxGeometryBuilder.BuildInteriorFillGeometry`, which has no cache) for its background and again for its overlay, and translated the points of its contents clip, at every draw. `MGOverlayPanel` sorted its children with LINQ at every draw, and `MGRectangle` made two brushes to paint its border. The key of the shared cache of `MGBoxGeometryBuilder` holds the position of a shape, so a view that moves added entries without end: 23 143 after 200 steps of a pan with 60 nodes.

## Decision

- An element with rounded corners keeps the shape, the mesh and the contents clip of its last draw (`RoundedBoxMemo`), and builds them again only when its box, its background padding, the clip bounds or the draw offset change.
- The shared cache of `MGBoxGeometryBuilder` is emptied when it holds 4096 geometries. No recency list: the emptying costs one frame of building, and the elements that do not move keep their own copy.
- `MGOverlayPanel` keeps its children in drawing order until a child is added, removed or replaced.
- Nothing of the public API changes.

## Consequences

A graph at rest is drawn without allocation, with the same pixels as before. A moving view still builds the geometry of what moves at each step; only the memory is bounded. A frame that needs more than 4096 different geometries would empty the cache again and again and allocate at every draw.
