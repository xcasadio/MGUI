# ADR-0049: The GPU test host leaks no USER object and creates no window at discovery

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: CasaEngine OpenSpec change `fix-testhost-user-object-leak` (design decisions D1, D1 bis, D2, D3, D4), CasaEngine ADR-0390, measurements in CasaEngine `docs/audits/testhost-user-object-exhaustion.md`

## Context

- `GpuFactAttribute` and `GpuTheoryAttribute` probed the graphics device in their constructor. xunit builds them during discovery,
  so every process of `MGUI.Tests` created the hidden SDL window of `HeadlessGame`, whatever the filter.
- The thread of `GpuDeviceHost` blocked on its work queue and never processed the messages of that window. SDL's raw-input
  joystick driver registers the window for the reports of HID game devices, and Windows queues one input handle, a USER object,
  per report.
- Measured on 2026-12-23: 177 USER objects after 0.4 s with a filter that matches no test; the `Integration` group stopped by an
  external watchdog at 2 052 after two seconds and 36 tests. A Windows process may own 10 000 USER objects; reaching the quota
  took the Windows shell down the same day, from `CasaEngine.Tests`, which uses the same host.
- xunit 2.9.3 has no built-in way to skip a test while it runs.

## Decision

- `GpuDeviceHost` sets `SDL_JOYSTICK_RAWINPUT=0` in the environment of the test process before it creates the game.
- Its thread waits for work 20 ms at a time and calls MonoGame's `Sdl.PumpEvents` (internal field, read by reflection) after
  each work item and while idle.
- The device is created by the first GPU test that runs. `GpuFact` and `GpuTheory` go through test case discoverers whose test
  case probes the device when it runs and reports itself skipped, with the reason, when there is none.
- The game is disposed on its thread when the process exits, with a wait bounded to two seconds.
- Every GPU test carries the traits `Category=Graphics` and `Category=NativeWindow`.
- `GpuDeviceHostResourceTests` fails when the USER objects grow by 200 or more in one second, thread idle or busy.

## Consequences

- Measured after the change: 1 USER object with a filter that matches no test (no window); `Integration`, 103 tests in 72 s,
  15 USER objects at most. With the raw-input driver left on and the pump active, the busy-thread test fails (17 to 1 265 in one
  second).
- No test of `MGUI.Tests` can read a physical game device through SDL's raw-input driver.
- A MonoGame upgrade that renames `Sdl.PumpEvents` fails with an explicit message.
- `MGUI.Core`, `MGUI.Shared` and the samples are not changed: an application runs MonoGame's loop, which processes the events.
