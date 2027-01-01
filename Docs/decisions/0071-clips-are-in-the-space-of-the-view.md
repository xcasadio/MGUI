# ADR-0071: Clip rectangles are in the space of the view

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: CasaEngine OpenSpec change `remove-duplicated-code`, task 4.2 (CasaEngine ADR-0054 holds the same rule for the engine backend).

## Context

The clip rectangles of the UI are computed in pixels of the view being drawn. MonoGame applies `GraphicsDevice.ScissorRectangle` in pixels of the render target, while it draws sprites from the origin of the viewport. `DrawTransaction` wrote the view rectangle to the device as it was, so a view that did not start at the corner of its target (the bands of a virtual resolution, a split screen) was clipped at the wrong place.

## Decision

- A rectangle written to the device scissor is moved by the origin of the current viewport, including the rectangle of the view used when a clip is removed.
- `CurrentClipBounds` moves the device scissor back, so that every caller keeps working in pixels of the view.
- A scissor saved before a clip is restored as the device held it.

## Consequences

- A view at the origin of its target draws the same pixels as before.
- A caller that sets the viewport itself while a clip is in force must push its clips again.
- Tests: `MGUI.Tests/Integration/ClipViewSpaceGpuTests.cs`.
