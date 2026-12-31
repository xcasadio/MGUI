# ADR-0062: The element that has the focus shows it, and a screen can choose how

- **Status**: Proposed
- **Date**: 2026-12-31
- **Source**: author's report of 2026-12-31 (nothing on screen shows which answer of a list is chosen); branch `fix/focused-element-visible` from `cfba1a4a`.

## Context

- An element drew its focused state only while `ActiveInputMode` was not `Pointer`. Any movement of the mouse, even outside the window, sets that mode. The mark went away and the focus stayed: the player no longer saw which button the next key would press. A focus given by code before the first key was never shown.
- The three built-in themes draw a focused button with a fill close to the normal one (rgb 0,108,214 against 41,132,221 in `Dark_Blue`), and as close to the hovered one.
- `Background` in XAML fills the normal and the focused states. A screen could set the background of the selected and of the disabled states, not the one of the focused state.

How modern engines do it: Unity's `Selectable` has one appearance per state (Highlighted, Pressed, Selected, Disabled) and stays Selected when the mouse moves. Godot draws a `focus` style box, a frame, over the button, apart from `hover`. Unreal draws a focus brush around the widget that got the focus from navigation. CSS has `:focus-visible`: shown for a focus given by the keyboard or by a script, not by a click.

## Decision

1. **When.** A focus given by the keyboard, the gamepad or code is shown until the focus moves, whatever the mouse does. A focus given by a click is not shown until a key or a button is pressed, then it stays. `ActiveInputMode` keeps its meaning.
2. **Hover.** The hover overlay is a separate layer. The mouse over the focused element shows both, except while the keyboard or the gamepad drives, as before.
3. **Themes.** `Button`, `ProgressButton`, `ToggleButton` and `ComboBox` draw a frame of 2 pixels inside their border when they have the focus, yellow in `Dark_Blue`, blue in `Light_Gray`, light blue in `Dark`. The contrast of the frame with the button is at least 3:1, and its color is not the one of the text, which can touch it. The hover keeps its light veil. It is the existing `BorderedFillBrush`, no new theme value.
4. **`FocusedBackground`.** A fill brush attribute on every element, beside `Background`, `SelectedBackground` and `DisabledBackground`. A style, a binding and a resource can set it, and a style refresh follows it. It is the attribute form of `BackgroundBrush.FocusedValue`. `BackgroundFocusedColor` is another thing: the veil laid under the mouse.
5. **Who wins.** `Background` alone still fills the focused state. With a `FocusedBackground`, wherever it comes from, it no longer does. Disabled wins over selected, and selected over focused, as before.

## Consequences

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

- The default button of a message box and a text box focused by code show their focus before any key.
- A checked toggle button and a button with `IsSelected` draw their selected state: the focus does not show on them. Changing that order is another decision.
- An animation of the `Background.Focused` color needs a solid brush. On these four controls the theme no longer gives one: set `FocusedBackground` to a color first.
- As for the other states, when the only style that set `FocusedBackground` goes away from a button that has no `Background`, a style refresh leaves the last value until the theme changes or the screen is loaded again.
