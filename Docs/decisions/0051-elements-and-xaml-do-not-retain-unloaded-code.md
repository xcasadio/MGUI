# ADR-0051: A window does not keep its removed elements, and reading XAML does not keep the loaded assemblies

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: the CasaEngine editor kept every reloaded gameplay assembly in memory after a play session (memory dumps of 2026-12-23). Related: ADR-0001. The number is provisional; ADR-0050 is used by another open branch.

## Context

A host can load code in a collectible `AssemblyLoadContext` (gameplay scripts, plugins) and unload it. One strong reference is enough to keep
the whole assembly. Two places of `MGUI.Core` held one:

- `MGElement`'s constructor subscribed strongly to `WindowDataContextChanged` and `OnWindowPositionChanged` of its window and never
  unsubscribed. An element removed from a window that stays open stayed alive with everything it references: tag, data context, bindings.
- `XAMLParser` read with the default schema context. To resolve `assembly=MGUI.Core`, `System.Xaml` walks the loaded assemblies, the most
  recent first, and stores each one in a static dictionary that is never emptied (`SafeSecurityHelper._assemblies`). Any XAML read while a
  collectible assembly is loaded kept it for the rest of the process, even when the document does not name it.

An element has no end of life in MGUI: no `Dispose`, it can be detached and attached again, so there is no moment to unsubscribe.

## Decision

- Each element subscribes through a `MGElement.WindowSubscription`, which references it weakly. The two subscriptions stay at the same places of
  the constructor, so the call order does not change, and an element that is alive, attached or not, receives both events as before.
- The subscriptions of collected elements do nothing. `MGWindow.PrepareElementSubscription` removes them when the number of element
  subscriptions has doubled since the last sweep, and never below 256. A window that never moves therefore keeps a bounded number of them.
- `XAMLParser` reads with `UnloadSafeXamlSchemaContext`, which resolves an assembly name in the same order as the default context, without the
  static cache.
- This is the second narrow weak event of MGUI, after `MGResources.WeakParentScopeForwarder`. It is not a general weak event mechanism.

## Consequences

- A removed element is collected while its window lives, and a collectible assembly is unloaded after XAML was read.
- An element that nothing references any more stops reacting to its window: code that relied on the window to keep an element alive must hold it.
- Cost, measured in Release on .NET 9: 180 bytes more per element created (4,963 to 5,143 for a spacer in a new window; 4,821 to 5,110 when
  20,000 are created in one window, sweeps included), and about 600 bytes more per XAML document read (432,074 to 432,602 for a small window).
  The time differences are below the noise of the measurements (1 to 4 µs per spacer, 0.5 to 1 ms per small document, on a loaded machine).
- The same strong subscription without an end remains in `MGGrid`, `MGContextMenu` and `MGXAMLDesigner` (`OnWindowPositionChanged`),
  `MGComboBox` (`ScaleChanged`), `MGImage` (named textures of the resources) and `XAML/Element` (`DataContextChanged` of the window). An element of
  these kinds removed from a live window is still kept. They were not found on the retention paths of the measured scenario and are not changed.
- An application that calls `System.Xaml` itself with the default schema context still fills the static cache.
