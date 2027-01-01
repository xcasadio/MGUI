# ADR-0066: A press belongs to the screen where it began

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: author's request of 2027-01-01 (the A button left down confirms the next screen); branch `fix/hovered-confirm` from `04ab87fa`.

## Context

- `GamePadTracker` repeats a held button after 350 ms, then every 120 ms, and the raw navigation path acts on each repeat. A button that opens a screen, held a little long, ran the focused button of that screen. B closed several screens in a row, and a held direction moved the focus of a screen that had just opened. The same goes for the repeats an application sends (`InputActionContext.IsRepeat`).
- `GamePadTracker` starts from an empty state. A new interface, as after a change of level, took what was already held for a new press. Nothing has the focus yet at that moment, so a held A ran nothing, thanks to ADR-0062, but the repeats of a held B closed the first screen of the new interface.
- [ADR-0025](0025-pause-the-raw-navigation-path.md) silences a button held through a pause, and [ADR-0062](0062-a-focused-button-or-drop-down-list-shows-it-and-a-screen-can-choose-how.md) the repeats of the press that gave the focus. Neither covers a press that did something on one screen and goes on over the next one.

How modern engines do it: a confirm answers a press, not a button that stays down. Unity's `InputSystemUIInputModule` submits on `WasPressedThisFrame` ([source, 1.7.0](https://github.com/Unity-Technologies/InputSystem/blob/1.7.0/Packages/com.unity.inputsystem/InputSystem/Plugins/UI/InputSystemUIInputModule.cs)). Godot's `BaseButton` ignores the echoes of `ui_accept` ([source](https://github.com/godotengine/godot/blob/master/scene/gui/base_button.cpp)).

## Decision

1. **A repeat acts only where its press began.** The navigation service remembers, for each gamepad button and each action an application sends, the navigation root at the press: the active menu, or the window. On another root the repeats do nothing, until the button is pressed again. This holds for every navigation button: confirm, cancel, directions, shoulders and triggers.
2. **The repeats of a confirm belong to the element it ran.** When the focus is on another element, they do nothing, even in the same window: a screen can replace its content without opening a window. On the same element they go on, as before: a button that adds one still does when A is held.
3. **What the gamepad holds at the first read of its tracker is not a press.** `WasPressed` and `WasTriggered` stay false until it is released and pressed again. `IsPressed` tells that it is down.
4. A repeat sent by an application that never sent the press acts, as before: there is nothing to compare it with.

**Rejected**: no repeat at all for the confirm. It is closer to the engines above, but it changes the buttons that rely on it, which nobody asked for.

## Consequences

- No public API changes. An application has nothing to do.
- A host that creates an interface while a button is down no longer has to wait for its release.
- A direction held across a window that opens stops there. The player presses it again.
- The keyboard and the mouse are not covered: `KeyboardTracker` and `MouseTracker` still take what is held at their first read for a press, and many existing tests press a key on the first frame. The navigation keys do no harm: they do not repeat, and nothing has the focus on that frame, so a held Enter or Escape runs nothing. A handler that an application puts on `Pressed` gets that press.
- A gamepad connected after the first read, or enabled again, with a button down still gives a press.
- A held A goes on running a button that opens windows without giving them the focus: the button keeps the focus, so each repeat opens one more. It was so before.
- A held B goes on repeating in the same window. A screen that replaces its content without opening a window is protected for the confirm only.
- Proved on injected states (`MGUI.Tests/Focus/HeldPressAcrossScreensTests.cs`), not on a real gamepad.
