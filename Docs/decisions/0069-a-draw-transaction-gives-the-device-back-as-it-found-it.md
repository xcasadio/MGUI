# ADR-0069: A draw transaction gives the graphics device back as it found it

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: task approved by the author on 2027-01-01 (branch `fix/restore-scissor-after-draw`). Replaces the last sentence of the re-arm bullet of ADR-0032.

## Context

The UI draws with the scissor test on, and its transaction left it on the `GraphicsDevice` with the rest of its states. ADR-0032 recorded this: what a use left on the device stayed. A later `Clear` or draw of the caller was then cut by a state it had not set: on the OpenGL backend a `Clear` was limited to the viewport, which made a CasaEngine graphics test read an uncleared pixel.

## Decision

- When a transaction is opened (constructed or re-armed), it keeps the render targets, the viewport, the scissor rectangle, the rasterizer, blend and depth-stencil states and the samplers of slots 0 to 2 of the device (slots 1 and 2 since 2027-01-01, as the transaction of CasaEngine did).
- `Dispose` ends the batch, then gives them back, whether the end of the batch succeeds or throws. This replaces what ADR-0032 said about the states left on the device.
- The same holds for the transaction of the CasaEngine backend (`CasaDrawTransaction`).
- A transaction opened while another one draws, on another renderer, gives back the states of the middle of that draw.

## Consequences

- A caller no longer guards a UI draw to protect these states.
- A caller that relied on what the UI left, such as its rasterizer state without culling, must set the state itself.
- A render target bound with `SetRenderTarget` and left bound at `Dispose` is unbound there. A target created with `RenderTargetUsage.DiscardContents` that is bound again loses its content.
- No allocation per frame, unless the caller has several render targets bound when it opens the transaction: reading them creates an array.
- Tests: `MGUI.Tests/Integration/MainRendererDrawTransactionGpuTests.cs`.
