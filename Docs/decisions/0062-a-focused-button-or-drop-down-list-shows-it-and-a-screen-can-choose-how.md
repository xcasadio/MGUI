# ADR-0062: A focused button or drop-down list shows it, and a screen can choose how

- **Status**: Proposed
- **Date**: 2026-12-31
- **Source**: author's report of 2026-12-31 (nothing on screen shows which answer of a list is chosen) and decision of the same day on the first confirm (point 1), completed on 2027-01-01 for a hovered button; branch `fix/focused-element-visible` from `cfba1a4a`.

## Context

- An element drew its focused state only while `ActiveInputMode` was not `Pointer`. Any movement of the mouse, even outside the window, sets that mode. The mark went away and the focus stayed: the player no longer saw which button the next key would press. A focus given by code before the first key was never shown.
- The three built-in themes draw a focused button with a fill close to the normal one (rgb 0,108,214 against 41,132,221 in `Dark_Blue`), and as close to the hovered one.
- `Background` in XAML fills the normal and the focused states. A screen could set the background of the selected and of the disabled states, not the one of the focused state.

Scope: when a focus is shown (point 1) and `FocusedBackground` (point 4) concern every element. The frame of the themes (point 3) concerns `Button`, `ProgressButton`, `ToggleButton` and `ComboBox` only. Sliders, check boxes, radio buttons, tabs, trees and the other controls keep the look they had.

How modern engines do it: Unity's `Selectable` has one appearance per state (Highlighted, Pressed, Selected, Disabled) and stays Selected when the mouse moves. Godot draws a `focus` style box, a frame, over the button, apart from `hover`. Unreal draws a focus brush around the widget that got the focus from navigation. CSS has `:focus-visible` (W3C, [Selectors Level 4](https://www.w3.org/TR/selectors-4/#the-focus-visible-pseudo), section 9.4). Its suggestions, which are not normative: a use of the keyboard or of another device that does not point indicates the focus, a pointing device does not unless the element takes text; when a script moves the focus, the new element indicates it if the previous one did, and does not otherwise; an element just displayed that gets the focus by itself, such as the button of a dialog, indicates it.

## Decision

1. **When.** `MGDesktop.IsFocusShown` tells it.
   - A focus given by the keyboard, the gamepad or code is shown until the focus moves, whatever the mouse does. For code this goes further than the suggestion of the W3C, which looks at the previous element: code gives the focus to say what the next key acts on, mostly in something it has just opened.
   - A focus given by a click is not shown until a key is pressed for the element, then it stays. A modifier, a lock or a function key, Pause, the context menu key, a volume or a media key, a key pressed with Ctrl, Alt or the Windows key, and a key that goes up are not for the element: Ctrl+S shows nothing.
   - **With nothing focused, the same keys and the gamepad give the focus** to the default, the last or the first element of the window. The others give none: a player who holds Shift, or presses F5 or Ctrl+S, does not see a button take the focus. A window that had the focus and closes still leaves it to the one below, even when a shortcut closed it.
   - **A direction, Tab or a confirm (Enter, Space, the A button) that gives the focus stops there.** Down marks the first element, and the next Down moves the mark. Enter marks the first button, and the next Enter runs it: the player had not seen what it would run. A direction does not change the value of a slider that gets the focus either. The rule is the same for the keyboard, the gamepad and the keys an application maps itself. **It holds until the press is released**: a button or a key held down repeats nothing, neither the confirm nor the direction, and only a new press acts. An element that had the focus before the press keeps the usual repeat. An application that sends its own actions says which ones are repeats (`InputActionContext.IsRepeat`). Shift+Tab gives the focus to the same element as Tab. It is about an element that has just got the focus from the press: one that had it, given by code or by a click, runs at the first confirm.
   - **Under a hovered button, the first confirm marks that button.** With nothing focused, the hover holds back the automatic focus, so the confirm gives the focus to the button under the mouse instead of the first one, and stops there. The next confirm runs it. A direction starts from the hovered button, as before. The same goes for any other element that takes the focus: a drop-down list, a list, a text box.
   - **A covered button does not count as hovered.** A menu, an open list, a modal window or another window can open over the button while the mouse stays still. The confirm then neither marks nor runs it. An open menu keeps the keys, wherever it is: the confirm marks its first item, as when the mouse is over nothing.
   - **A focus given back comes back as it was**, shown or not: when a menu or a color popup closes, and through `MGElement.RestoreFocus(wasFocusShown)` for the screens and the dialogs of an application. It is also shown when the keyboard or the gamepad closes them. A player who only uses the mouse never sees a frame on the button that opened a screen.
   - **A menu or a color popup that closes never keeps the focus.** When nothing had it before, or when the element that had it can no longer take it, the row that was chosen loses it, otherwise each confirm would run it again on a menu that is gone. A menu closed with the keyboard or the gamepad then leaves the focus to the window below, shown, as a window that closes does, unless the mouse is over an element; one closed with the mouse leaves none. The rows of a parent menu lose it too when a choice in a submenu closes both.
   - Whether to show it is decided when the focus is asked for, not one update later when it moves: a movement of the mouse in between changes nothing.
   - `ActiveInputMode` keeps its meaning.
2. **Hover.** The hover overlay is a separate layer. The mouse over the focused element shows both, except while the keyboard or the gamepad drives, as before.
3. **Themes.** `Button`, `ProgressButton`, `ToggleButton` and `ComboBox` draw a frame of 2 pixels inside their border when they have the focus, yellow in `Dark_Blue`, blue in `Light_Gray`, light blue in `Dark`. The contrast of the frame with the button is at least 3:1, and its color is not the one of the text, which can touch it: the frame is one pixel thicker than the default vertical padding of a button, 1. A vertical padding of 3 keeps them apart. The default stays, a change would make the buttons of every screen higher. The hover keeps its light veil. It is the existing `BorderedFillBrush`, no new theme value.
4. **`FocusedBackground`.** A fill brush attribute on every element, beside `Background`, `SelectedBackground` and `DisabledBackground`. A style, a binding and a resource can set it, and a style refresh follows it: a `Background` that a style brings or changes never takes the place of a bound or resource `FocusedBackground`, even one that has no value yet. As for every attribute, a style wins over a dynamic resource. It is the attribute form of `BackgroundBrush.FocusedValue`. `BackgroundFocusedColor` is another thing: the veil laid under the mouse.
5. **Who wins.** `Background` alone still fills the focused state. With a `FocusedBackground`, wherever it comes from, it no longer does. Disabled wins over selected, and selected over focused, as before.

## Consequences

- The public API gains `FocusedBackground` in XAML, `MGDesktop.IsFocusShown` and `MGElement.RestoreFocus(bool)`.
- A screen with the backgrounds of the theme shows a frame on the focused button, with nothing to change.
- **A screen that sets `Background` on its buttons keeps its appearance, and shows no focus.** To add the mark, set `FocusedBackground` on the button or once in a style:

  ```xml
  <Style TargetType="Button">
    <Setter Property="FocusedBackground" Value="Orange" />
  </Style>

  <Button Background="Maroon">
    <Button.FocusedBackground>
      <BorderedFillBrush BorderThickness="2" BorderBrush="White" FillBrush="Maroon" />
    </Button.FocusedBackground>
  </Button>
  ```

- A screen opened with a function key or a shortcut, that gives the focus to nothing, has none until the next key, and its first Enter only shows the focus. A screen meant for the keyboard, or that has a default choice, gives the focus itself when it opens: one press then validates, as in a message box. A nested or modal window still gets the focus when it opens.
- The default button of a message box and a text box focused by code show their focus before any key.
- A checked toggle button and a button with `IsSelected` draw their selected state: the focus does not show on them. Changing that order is another decision.
- An animation of the `Background.Focused` color needs a solid brush. On these four controls the theme no longer gives one: set `FocusedBackground` to a color first.
- As for the other states, when the only style that set `FocusedBackground` goes away from a button that has no `Background`, a style refresh leaves the last value until the theme changes or the screen is loaded again.
