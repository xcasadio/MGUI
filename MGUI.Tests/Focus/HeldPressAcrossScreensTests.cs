using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input.Semantic;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Focus;

/// <summary>A press belongs to the screen where it began: held, it does nothing on the next one (ADR-0066).</summary>
public class HeldPressAcrossScreensTests
{
    private static readonly GamePadState NoButton = Holding();

    /// <summary>1.6 seconds, well past the first repeat of a held gamepad button.</summary>
    private const int HeldFrames = 100;

    private GraphTestRuntime _runtime = null!;
    private MGDesktop _desktop = null!;
    private int _elapsedMs;

    public HeldPressAcrossScreensTests()
    {
        StartAnInterface();
    }

    [Fact]
    public void AConfirmHeld_DoesNotRunTheButtonOfTheScreenItOpened_UntilItIsPressedAgain()
    {
        var (_, buttons) = AddScreen();
        var clicks = 0;
        MGButton opened = null!;
        buttons[0].AddCommandHandler((_, _) =>
        {
            opened = AddScreen().Buttons[0];
            opened.AddCommandHandler((_, _) => clicks++);
        });
        Focus(buttons[0]);

        //  A window takes the focus once it is laid out.
        Frames(Holding(Buttons.A), 2);
        opened.Focus();
        Frames(Holding(Buttons.A), HeldFrames);
        Assert.Same(opened, _desktop.FocusedKeyboardHandler);
        Assert.Equal(2, _desktop.Windows.Count);
        Assert.Equal(0, clicks);

        Frames(NoButton, 1);
        Frames(Holding(Buttons.A), 1);
        Assert.Equal(1, clicks);
    }

    /// <summary>A screen can also replace its content: what is under the held button is no longer what the player confirmed.</summary>
    [Fact]
    public void AConfirmHeld_DoesNotRunAnotherButtonOfTheSameScreen()
    {
        var (_, buttons) = AddScreen();
        var clicks = 0;
        buttons[0].AddCommandHandler((_, _) => buttons[1].Focus());
        buttons[1].AddCommandHandler((_, _) => clicks++);
        Focus(buttons[0]);

        Frames(Holding(Buttons.A), HeldFrames);

        Assert.Same(buttons[1], _desktop.FocusedKeyboardHandler);
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void ACancelHeld_ClosesOneScreenOnly()
    {
        AddScreen(closesOnCancel: true);
        AddScreen(closesOnCancel: true);
        var (_, buttons) = AddScreen(closesOnCancel: true);
        Focus(buttons[0]);

        Frames(Holding(Buttons.B), HeldFrames);
        Assert.Equal(2, _desktop.Windows.Count);

        Frames(NoButton, 1);
        Frames(Holding(Buttons.B), 1);
        Assert.Single(_desktop.Windows);
    }

    [Fact]
    public void ADirectionHeld_DoesNotMoveTheFocusOfTheNextScreen_UntilItIsPressedAgain()
    {
        var (_, buttons) = AddScreen(buttonCount: 40);
        Focus(buttons[0]);
        Frames(Holding(Buttons.DPadDown), 40);
        Assert.NotSame(buttons[1], _desktop.FocusedKeyboardHandler);

        var (_, next) = AddScreen();
        Frames(Holding(Buttons.DPadDown), 2);
        next[0].Focus();
        Frames(Holding(Buttons.DPadDown), HeldFrames);
        Assert.Same(next[0], _desktop.FocusedKeyboardHandler);

        Frames(NoButton, 1);
        Frames(Holding(Buttons.DPadDown), 1);
        Frames(NoButton, 1);
        Assert.Same(next[1], _desktop.FocusedKeyboardHandler);
    }

    /// <summary>An application that maps its own keys sends their repeats itself.</summary>
    [Fact]
    public void ARepeatedAction_DoesNothingOnTheNextScreen_UntilItIsPressedAgain()
    {
        _desktop.UseRawNavigationInput = false;
        var (_, buttons) = AddScreen();
        Focus(buttons[0]);
        Send(InputAction.NavigateDown, isRepeat: false);
        Assert.Same(buttons[1], _desktop.FocusedKeyboardHandler);

        var (_, next) = AddScreen();
        Focus(next[0]);
        Send(InputAction.NavigateDown, isRepeat: true);
        Assert.Same(next[0], _desktop.FocusedKeyboardHandler);

        Send(InputAction.NavigateDown, isRepeat: false);
        Assert.Same(next[1], _desktop.FocusedKeyboardHandler);
        Send(InputAction.NavigateDown, isRepeat: true);
        Assert.Same(next[2], _desktop.FocusedKeyboardHandler);
    }

    /// <summary>A new interface, as after a change of level: what is already held when it starts was pressed before it.</summary>
    [Fact]
    public void AGamepadButtonHeldWhenAnInterfaceStarts_RunsNothing_UntilItIsPressedAgain()
    {
        _desktop.InputTracker.GamePad.StateOverride = Holding(Buttons.A);
        var clicks = StartWithAFocusedButton();

        Frames(Holding(Buttons.A), HeldFrames);
        Assert.Equal(0, clicks());

        Frames(NoButton, 1);
        Frames(Holding(Buttons.A), 1);
        Assert.Equal(1, clicks());
    }

    [Fact]
    public void ACancelHeldWhenAnInterfaceStarts_DoesNotCloseItsScreen_UntilItIsPressedAgain()
    {
        var (_, buttons) = AddScreen(closesOnCancel: true);
        Frames(Holding(Buttons.B), 2, Keys.Escape);
        buttons[0].Focus();
        Frames(Holding(Buttons.B), HeldFrames, Keys.Escape);
        Assert.Single(_desktop.Windows);

        Frames(NoButton, 1);
        Frames(Holding(Buttons.B), 1);
        Assert.Empty(_desktop.Windows);
    }

    [Fact]
    public void AKeyHeldWhenAnInterfaceStarts_RunsNothing_UntilItIsPressedAgain()
    {
        var clicks = StartWithAFocusedButton(Keys.Enter);

        Frames(NoButton, HeldFrames, Keys.Enter);
        Frames(NoButton, 2);
        Assert.Equal(0, clicks());

        Frames(NoButton, 1, Keys.Enter);
        Frames(NoButton, 1);
        Assert.Equal(1, clicks());
    }

    /// <summary>The state tells what is down, and no button fires.</summary>
    [Fact]
    public void WhatTheGamepadHoldsAtTheFirstRead_IsNotAPress()
    {
        StartAnInterface();

        Frames(Holding(Buttons.A), 1);
        Assert.True(_desktop.InputTracker.GamePad.IsPressed(MGUI.Shared.Input.GamePad.GamePadButton.A));
        Assert.False(_desktop.InputTracker.GamePad.WasPressed(MGUI.Shared.Input.GamePad.GamePadButton.A));
        Assert.False(_desktop.InputTracker.GamePad.HasActivity());

        Frames(Holding(Buttons.A), HeldFrames);
        Assert.False(_desktop.InputTracker.GamePad.HasActivity());

        Frames(NoButton, 1);
        Frames(Holding(Buttons.A), 1);
        Assert.True(_desktop.InputTracker.GamePad.WasPressed(MGUI.Shared.Input.GamePad.GamePadButton.A));
    }

    private sealed class CancelButton : MGButton
    {
        public CancelButton(MGWindow window) : base(window) { }

        public override bool TryHandleNavigationAction(UINavigationAction action)
            => action == UINavigationAction.Cancel ? ParentWindow.TryCloseWindow() : base.TryHandleNavigationAction(action);
    }

    private static GamePadState Holding(params Buttons[] buttons) => new(Vector2.Zero, Vector2.Zero, 0f, 0f, buttons);

    private void StartAnInterface()
    {
        _runtime = new GraphTestRuntime(new Rectangle(0, 0, 800, 600));
        _desktop = new MGDesktop(_runtime);
    }

    /// <summary>A new interface that finds these inputs held, and gives the focus to its button.</summary>
    private Func<int> StartWithAFocusedButton(params Keys[] heldKeys)
    {
        var held = _desktop.InputTracker.GamePad.StateOverride ?? NoButton;
        StartAnInterface();
        var (_, buttons) = AddScreen();
        var clicks = 0;
        buttons[0].AddCommandHandler((_, _) => clicks++);
        Frames(held, 2, heldKeys);
        buttons[0].Focus();
        return () => clicks;
    }

    private (MGWindow Window, List<MGButton> Buttons) AddScreen(int buttonCount = 3, bool closesOnCancel = false)
    {
        MGWindow window = new(_desktop, 0, 0, 200, 600);
        MGStackPanel panel = new(window, Orientation.Vertical);
        List<MGButton> buttons = new();
        for (var i = 0; i < buttonCount; i++)
        {
            MGButton button = closesOnCancel ? new CancelButton(window) : new MGButton(window);
            button.PreferredHeight = 14;
            buttons.Add(button);
            panel.TryAddChild(button);
        }

        window.SetContent(panel);
        _desktop.Windows.Add(window);
        return (window, buttons);
    }

    private void Focus(MGElement element)
    {
        Frames(NoButton, 2);
        element.Focus();
        Frames(NoButton, 2);
        Assert.Same(element, _desktop.FocusedKeyboardHandler);
    }

    private void Send(InputAction action, bool isRepeat)
    {
        InputActionContext context = new(InputActionSource.Keyboard, isRepeat ? InputActionPhase.Repeated : InputActionPhase.Pressed,
            TimeSpan.FromMilliseconds(_elapsedMs), isRepeat, Keys.J);
        _desktop.TryHandleInputAction(new InputActionEvent(action, context));
        Frames(NoButton, 1);
    }

    private void Frames(GamePadState gamePad, int count, params Keys[] keys)
    {
        _desktop.InputTracker.GamePad.StateOverride = gamePad;
        for (var i = 0; i < count; i++)
        {
            _runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(_elapsedMs),
                TimeSpan.FromMilliseconds(16),
                new MouseState(700, 500, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState(keys)));
            _desktop.Update();
            _elapsedMs += 16;
        }
    }
}
