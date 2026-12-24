# ADR-0050: A window notifies its elements through weak references

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: branch `fix/element-window-subscriptions`, a separate change approved by the author after process dumps of the CasaEngine editor

## Context

- The constructor of `MGElement` subscribed two lambdas to its window, on `WindowDataContextChanged` and `OnWindowPositionChanged`, and nothing removed them. Every element ever created for a window lived as long as the window, with all it references. In a dump of the editor, 129,000 of 295,000 reachable objects were held only by these handlers.
- The same pattern existed in `MGGrid`, `MGXAMLDesigner` and `MGContextMenu` (window position), `MGComboBox` (window scale), a nested window, tooltip or menu that was never closed (data context of its parent), the list of the menus whose submenus a window draws, `MGImage` (named textures of its resource scope), and `MGContextMenuItem` (three events of its menu, so a menu with an `ItemsFactory` kept the items of every opening).
- `MGElement` has no dispose hook, and a removed element may be attached again. An element that is not in the tree receives the notifications too: its data context and its bounds are right as soon as it is attached.
- Alternatives considered: walking the live tree at each notification skips detached elements and changes the order; subscribing on attachment and unsubscribing on detachment must replay what a detached element missed, which changes the number of notifications, and must follow every ancestor; a weak forwarder per element on the public events (the shape of ADR-0001) leaves its dead handlers in the event, each removed at a linear cost.

## Decision

- A window keeps the elements created for it, itself included, and the windows whose parent it is, in one ordered list of weak references, `WeakElementList<T>`. It calls the internal virtual methods `MGElement.OnWindowDataContextChanged`, `OnWindowMoved` and `OnWindowScaleChanged` on each, in creation order, then raises the public event. No element subscribes to an event of its window.
- `WeakElementList<T>` visits the elements present when the enumeration starts, whatever its body adds or enumerates. Collected entries are dropped in place at the end of an enumeration, and by `Add` each time the list has doubled. Neither allocates during a notification.
- The images that resolve a `SourceName` are listed the same way by their resource scope, and the menus whose submenus a window draws by that window.
- An item of a context menu follows its menu by ordinary subscriptions, removed when it leaves the menu. If it is added back, it applies the header size and the button wrapper it missed, and evaluates `ComputeIsVisible`, because a handler of `ContextMenuOpening` may add it during an opening. The menu keeps its subscription order, because a handler of `ContextMenuOpening` may prepare what `ComputeIsVisible` reads.
- This extends the single weak link of ADR-0001 to these three lists. It is still not a general weak event mechanism: the lists are internal and typed.

## Consequences

- An element that is removed, rebuilt or never attached is collected while its window stays open. An element that something else references is notified as before, attached or not.
- Order: among elements it is unchanged. A subscriber to the public events of the window, or to `OnTextureAdded` and `OnTextureRemoved`, now runs after all the elements; before, it ran after those created before its subscription only.
- Creating an element registers it without a lock, so elements must be created on the UI thread; the event subscription it replaces was atomic. The file watcher of `MGXAMLDesigner`, which rebuilt its content on a thread of the pool, now sets a flag that the designer's next update consumes. This also closes the exception left open by ADR-0019.
- An element that only its window kept alive no longer reacts once collected. Code that relied on it must keep a reference.
- Measured in Release, before then after, two runs each: 40 rebuilds of a panel of 500 rows leave 40,000 then 1,000 live row elements, and the heap grows by 317 MB then 9.6 MB; creating and attaching a text block allocates 9,070 then 8,812 bytes and takes 8.2 to 11.9 then 8.8 to 8.9 microseconds; moving a window of 5,000 text blocks takes 368 to 369 then 365 to 393 microseconds and allocates 32 then 0 bytes; changing its data context takes 29 then 36 to 39 microseconds, the cost of reading 5,000 weak references.
- Not changed, and still able to keep a removed element alive: a data binding never removed (`DataBindingManager` is a static registry, ADR-0019), including those of the nested objects that `Element.ProcessBindings` also ties to the window's `DataContextChanged`; a radio button, which stays in its `MGRadioButtonGroup` until `RemoveRadioButton`; an items control whose `ItemsSource` collection lives on; a colour control given a shared `IColorPickService`; `MGContextMenu.Items.Clear()`, where `ClearItems()` must be used.
- Pinned by `MGUI.Tests/Architecture/WindowElementLifetimeTests.cs` and `MGUI.Tests/Architecture/WindowNotificationTests.cs`.
