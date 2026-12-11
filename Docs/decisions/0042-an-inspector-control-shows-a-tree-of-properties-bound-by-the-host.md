# ADR-0042: An inspector control shows a tree of properties bound by the host

- **Status**: Accepted
- **Date**: 2026-12-11
- **Source**: this chantier: CasaEngine plan `docs/tasks/inspector-control-tasks.md` (decisions D1 to D10) and analysis `docs/audits/inspector-control-analysis.md` §3, in the CasaEngine repository. Number 0041 is used by an unmerged record on branch `fix/deferred-keyboard-focus`.

## Context

`MGPropertyGrid` edits the properties of one object found by reflection: flat categories, a fixed set of private editors (`Bool`, `Int`, `Float`, `Double`, `String`, `Color`), no nested groups, no indentation, no shared resizable label column, no reset to default, no search, and it calls property setters itself. The CasaEngine editor needs a panel like the Unreal *Details* panel and the Unity *Inspector*: nested collapsible groups, a label column shared by every row with a draggable splitter, value editors registered per type by the host (vectors, enumerations, asset pickers), disabled and indented rows, reset to default, search, collapsed state kept across selections and sessions, and every edit recorded by the host's undo history. `VirtualizingStackPanel` requires a uniform item height, which inspector rows do not have.

## Decision

- A new control, `MGInspector`, in `MGUI.Core/UI/Inspector/`. `MGPropertyGrid` and its public API stay unchanged; its task list `docs/Tasks/propertygrid-tasks.md` is superseded by this control.
- Three layers:
  - a UI-free node model (category, group, property, custom row, decorator), each node with a stable path identifier, built through a fluent builder; a reflection provider fills the builder from `System.ComponentModel` attributes, with its own per-type cache and typed accessors (`MGPropertyGridDescriptorCache` only knows its six editor kinds and reads values boxed);
  - public value editors (`IInspectorValueEditor`) created by factories registered per editor key or value type in a per-control registry, pooled by key and re-bound when the selection changes;
  - the view: one flattened list of visible nodes, rebuilt only on expand, collapse, filter or selection change; rows draw indentation, label, splitter, editor and a fixed reset column.
- Properties are read and written through `IInspectorProperty`, implemented by the host. The control keeps no undo stack: the host's implementation records history entries.
- Collapsed state is read and written through `IInspectorExpansionStore`, keyed by node path; the default store keeps it in memory. The label column width is one value of the control, in pixels, clamped between a minimum and a maximum fraction of the control width.
- No variable-height virtualization in the first version: rows outside the viewport are neither updated, drawn nor hit-tested (as in `MGPropertyGrid`'s rows panel), the content of a collapsed group is created on its first expansion, and editors are reused.

## Consequences

- Hosts own persistence and undo; MGUI owns layout, input and drawing, with no allocation in layout, input and draw.
- Mixed values (several selected objects that differ) are part of the property contract from the first version, even if a host edits one object.
- Large inspectors (thousands of rows) may need real virtualization later: a new record would supersede the last bullet.
- Two property editing controls coexist in MGUI; `MGPropertyGrid` receives no new features.
