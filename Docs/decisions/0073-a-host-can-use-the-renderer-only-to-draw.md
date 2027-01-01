# ADR-0073: A host can use the renderer only to draw

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: CasaEngine OpenSpec change `remove-duplicated-code`, task 4.3, design D3 (CasaEngine ADR-0639).

## Context

CasaEngine has its own `IUIDesktopRuntime`, with its own input tracker and no list of views, and is to draw with the drawing code of MGUI instead of a copy of it. The constructor of `MainRenderer` subscribed to the update events of its host and read the raw input there, so a second runtime on the same host would have read every input twice.

## Decision

- `MainRenderer.CreateForDrawingOnly` creates a renderer that has the draw transaction and the drawing resources, subscribes to no event of the host and reads no input. Its `Input` and `RawInputSource` are null.
- The host stays the runtime of its desktops: it hands the transaction of the renderer to them, and assigns the renderer the text engine it measures with.
- The public constructor behaves as before.

Rejected: moving the drawing resources to a new class that both renderers would use. It moves most of `MainRenderer` for the same result.

## Consequences

- A renderer that only draws cannot be the runtime of a desktop: `MGDesktop` would find no input.
- The renderer of a drawing transaction (`IUIRenderContext.Renderer`) is then the `MainRenderer`, not the runtime of the host. Nothing in MGUI reads it.
- Views are still registered by whoever calls `RegisterView`; a host that keeps no list does not call it on the renderer.
- Tests: `MGUI.Tests/Integration/MainRendererDrawTransactionGpuTests.cs`.
