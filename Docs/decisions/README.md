# Architecture Decision Records

This folder records the architecture decisions of this repository: architecture, data formats, public APIs, backends, and the rules that govern the AI agents working on it.

## Rules

- One file per decision, named `NNNN-short-title.md` with an increasing four-digit number. Decisions taken together on the same theme may share one file.
- Written in English, from the template [template.md](template.md): Status, Date, Source, Context, Decision, Consequences.
- Every decision taken during a plan or a discussion is recorded here, at the time it is taken (skill `adr`).
- Backfilled decisions keep a `Source` pointing at the original document. Existing audits are read-only: the decision is copied here, the audit is not edited.
- A decision is never rewritten: a change is a new record that supersedes the old one, whose status becomes `Superseded by ADR-XXXX`.

## Index

| ADR | Title | Status | Date |
|---|---|---|---|
| ADR-0001 | Tie DynamicResource subscriptions to tree membership with a single weak scope link | Accepted | 2026-09-07 |
| ADR-0002 | Align the docking part vocabulary on the framework's shared roles | Accepted | 2026-09-07 |
| ADR-0003 | Clear the MGTabControl selection when the removed selected tab has no successor | Accepted | 2026-09-07 |
| ADR-0004 | Resolve hit-test occlusion from the window that displays an element | Accepted | 2026-09-07 |
| ADR-0005 | Per-element resolved value store for seven pilot properties | Accepted | 2026-09-07 |
| ADR-0006 | Animation system: render-only transform, desktop-owned engine and value model | Accepted | 2026-09-12 |
| ADR-0007 | Animation V2: composition, keyframes, named visual states and style integration | Accepted | 2026-09-12 |
| ADR-0008 | Animation V3: editor readiness, remaining pilot limits and ad hoc migrations | Accepted | 2026-09-13 |
| ADR-0009 | Animation V4: brushes as freezable, animatable data objects | Accepted | 2026-09-14 |
| ADR-0010 | XAML editor V1: text as the source of truth, loader source positions, separate MGUI.Editor library | Proposed | 2026-09-17 |
| ADR-0011 | Animation V5: awaitable animations, smooth scrolling, texture frames, layout transitions, enter and exit animations | Accepted | 2026-09-17 |
| ADR-0012 | Keep emptied docking tab groups as placeholders and persist panel places in layout format 2.0 | Accepted | 2026-09-17 |
| ADR-0013 | A name identifies one element of a window, and saying so is the loader's job | Accepted | 2026-09-18 |
| ADR-0014 | One rule for keyboard focus navigation, and text entry controls as navigation targets | Accepted | 2026-09-18 |
| ADR-0015 | Containers announce their children through the content-host chain | Accepted | 2026-09-19 |
| ADR-0016 | Host-resolved and animated image sources, bindable canvas coordinates, and allocation-free binding pushes | Accepted | 2026-09-24 |
| ADR-0017 | Reserve the TreeView expander column at a fixed width on every item | Accepted | 2026-09-24 |
| ADR-0018 | A modal message box hosted in the desktop overlay, and the floating-window cause of a panel close | Accepted | 2026-09-25 |
| ADR-0019 | The data binding registry stays single-threaded, and the tests that reach it never run in parallel | Accepted | 2026-09-26 |
| ADR-0020 | Bindable render transform, through two new attributes renamed onto the existing nested target path | Accepted | 2026-09-26 |
| ADR-0021 | Image brightness above 1, drawn as the image plus an additive pass | Accepted | 2026-10-06 |
| ADR-0022 | An allocation-free slider drag, from the input trackers to the value subscriber | Accepted | 2026-10-06 |
| ADR-0023 | Text lines are sized by the ink of a shared repertoire, and drawn at the scale they are measured with | Accepted | 2026-10-08 |
| ADR-0024 | An image picks its blend mode, and the subtractive mode joins BlendType | Accepted | 2026-10-31 |
| ADR-0025 | A host can pause the raw navigation path, and what was held stays silent afterwards | Accepted | 2026-11-01 |
| ADR-0026 | Text engines measure and draw a span of characters | Accepted | 2026-11-14 |
| ADR-0027 | A clip scope can be re-armed, so a backend pushes clips without allocating | Accepted | 2026-11-15 |
| ADR-0028 | The runtime method that opens a draw transaction is named BeginDrawTransaction | Accepted | 2026-11-15 |
| ADR-0029 | DrawSettings holds nothing but its parameters | Accepted | 2026-11-15 |
| ADR-0030 | An open tag character that opens no well formed tag is a literal character | Accepted | 2026-11-15 |
| ADR-0031 | Temporary draw state changes and clips are designated by generation handles | Accepted | 2026-11-16 |
| ADR-0032 | The MonoGame backend keeps one draw transaction per renderer | Accepted | 2026-11-16 |
| ADR-0033 | The grammar of markup tags is ASCII | Accepted | 2026-11-16 |
| ADR-0034 | The input event arguments are reused | Accepted | 2026-11-16 |
| ADR-0035 | The rectangle clips of an element are pushed as rectangles, without a clip definition | Accepted | 2026-11-16 |
| ADR-0036 | The dock host keeps one drop target | Accepted | 2026-11-16 |
| ADR-0037 | The caret geometry of a text box reads the text layouts | Accepted | 2026-11-16 |
| ADR-0038 | A polygon is triangulated by a public triangulator that keeps its buffers, with the same algorithm as MonoGame.Extended | Accepted | 2026-11-17 |
| ADR-0039 | A video element plays host video sources (numbered ADR-0026 until 2026-11-19) | Accepted | 2026-11-08 |
| ADR-0040 | A video element exposes the video it plays | Accepted | 2026-11-30 |
| ADR-0042 | An inspector control shows a tree of properties bound by the host | Accepted | 2026-12-11 |
| ADR-0043 | A desktop lays out its invalidated windows between update and draw | Proposed | 2026-12-12 |
| ADR-0044 | The hovered element is tested again after a layout | Proposed | 2026-12-12 |
| ADR-0045 | A property row shows an error message under its value | Accepted | 2026-12-13 |
| ADR-0046 | A row shows why a typed number was not applied | Accepted | 2026-12-13 |
| ADR-0047 | Inspector property fields keep undo and redo within a text draft | Proposed | 2026-12-19 |
| ADR-0048 | An animation document is written from element names, with no live element | Accepted | 2026-12-23 |
| ADR-0049 | The GPU test host leaks no USER object and creates no window at discovery | Accepted | 2026-12-23 |
| ADR-0050 | A window notifies its elements through weak references | Proposed | 2026-12-23 |
| ADR-0051 | A space at a soft wrap hangs at the end of the line | Proposed | 2026-12-23 |
| ADR-0052 | A text block draws a whole number of characters, and a fixed space | Proposed | 2026-12-23 |
| ADR-0053 | A single comma is a decimal separator in inspector number fields | Accepted | 2026-12-25 |
| ADR-0054 | Tab never changes a combo box value, and a value outside the list is left alone | Accepted | 2026-12-25 |
| ADR-0055 | Up and Down do not pass over an element in line | Accepted | 2026-12-25 |
| ADR-0056 | Arrows and the gamepad reach what the scrolling of a ScrollViewer hides | Accepted | 2026-12-25 |
| ADR-0057 | Docking draws a panel title as written, never as inline formatting | Accepted | 2026-12-26 |
| ADR-0058 | A window and an overlay wire their own close button, whatever template provides it | Accepted | 2026-12-26 |
| ADR-0059 | A window carries what was put on its title bar to the parts of a new template | Accepted | 2026-12-26 |
| ADR-0060 | A context menu template declares the window chrome only, the menu owns its scroll viewer and items panel | Accepted | 2026-12-26 |
| ADR-0061 | A block of text keeps its width and is never broken | Proposed | 2026-12-29 |
| ADR-0062 | A focused button or drop-down list shows it, and a screen can choose how | Proposed | 2026-12-31 |
| ADR-0063 | A laid out stack child that only slides is shifted instead of arranged again | Accepted | 2026-12-31 |
| ADR-0064 | A tree row can be painted as selected without being the selection | Proposed | 2027-01-01 |
| ADR-0065 | The built-in font family is `Sans`, shipped as Liberation Sans | Accepted | 2026-12-31 |
| ADR-0066 | A press belongs to the screen where it began | Proposed | 2027-01-01 |
| ADR-0067 | The icons come from Lucide, and the sample icons belong to the samples | Accepted | 2027-01-01 |
| ADR-0068 | A host can take a named element out of a parsed document | Accepted | 2027-01-01 |
| ADR-0069 | A draw transaction gives the graphics device back as it found it | Accepted | 2027-01-01 |
| ADR-0070 | A letter typed with Control or Alt writes no text | Accepted | 2027-01-01 |
| ADR-0071 | Clip rectangles are in the space of the view | Accepted | 2027-01-01 |
| ADR-0072 | A nested drop target keeps the drop | Accepted | 2027-01-01 |
| ADR-0073 | A host can use the renderer only to draw | Accepted | 2027-01-01 |
| ADR-0074 | An Inspector vector row takes two levels when narrow | Accepted | 2027-01-01 |
| ADR-0075 | The Inspector rounds numbers at rest and fits its label column on a double click | Accepted | 2027-01-02 |
| ADR-0076 | An element keeps its rounded geometry, and the shared geometry cache is bounded | Accepted | 2027-01-02 |
| ADR-0077 | A slider value label has its own room beside the track | Accepted | 2027-01-02 |
| ADR-0078 | A graph host supplies its type rule and its history | Accepted | 2027-01-02 |
| ADR-0079 | A control acts only on the release of a press it received | Accepted | 2027-01-02 |
| ADR-0080 | A color field can preview the colour while it is chosen | Accepted | 2027-01-02 |
| ADR-0081 | A graph node is clipped to a rectangle and rounds its own parts | Rejected | 2027-01-02 |
| ADR-0082 | A color picker popup can be resized, and a color code can be typed in the field | Accepted | 2027-01-02 |
