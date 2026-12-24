# ADR-0053: Reading XAML does not keep the loaded assemblies

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: the CasaEngine editor kept every reloaded gameplay assembly in memory after a play session (memory dumps of 2026-12-23). Related: ADR-0050, which settles the other half of that defect, the elements kept by their window.

## Context

A host can load code in a collectible `AssemblyLoadContext` (gameplay scripts, plugins) and unload it. One strong reference is enough to keep
the whole assembly.

`XAMLParser` read with the default schema context. To resolve `assembly=MGUI.Core`, `System.Xaml` walks the loaded assemblies, the most recent
first, and stores each one in a static dictionary that is never emptied (`SafeSecurityHelper._assemblies`). Any XAML read while a collectible
assembly is loaded kept it for the rest of the process, even when the document does not name it.

## Decision

- `XAMLParser` reads with `UnloadSafeXamlSchemaContext`, which resolves an assembly name in the same order as the default context, without the
  static cache.

## Consequences

- A collectible assembly is unloaded after XAML was read.
- Cost, measured in Release on .NET 9: about 600 bytes more per XAML document read (432,074 to 432,602 for a small window). The time difference is
  below the noise of the measurements.
- An application that calls `System.Xaml` itself with the default schema context still fills the static cache.
