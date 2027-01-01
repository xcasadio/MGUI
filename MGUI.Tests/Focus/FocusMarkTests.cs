using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input.GamePad;
using MGUI.Shared.Input.Semantic;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Focus;

/// <summary>When the element that has the focus shows it, and how the built-in themes draw it (ADR-0062).</summary>
public class FocusMarkTests
{
    private static readonly GamePadState NoButton = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Array.Empty<Buttons>());
    private static readonly GamePadState HoldingDown = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Buttons.DPadDown);
    private static readonly GamePadState HoldingRight = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Buttons.DPadRight);
    private static readonly GamePadState HoldingA = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Buttons.A);
    private static readonly Point Nowhere = new(700, 500);

    /// <summary>1.6 seconds, well past the first repeat of a held gamepad button.</summary>
    private const int HeldFrames = 100;

    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 800, 600));
    private readonly MGDesktop _desktop;
    private readonly MGWindow _window;
    private readonly MGButton _first;
    private readonly MGButton _second;
    private Point _mouse = Nowhere;
    private int _elapsedMs;

    public FocusMarkTests()
    {
        _desktop = new MGDesktop(_runtime);
        _window = new MGWindow(_desktop, 0, 0, 200, 200);
        MGStackPanel panel = new(_window, Orientation.Vertical);
        _first = new MGButton(_window) { PreferredHeight = 40 };
        _second = new MGButton(_window) { PreferredHeight = 40 };
        panel.TryAddChild(_first);
        panel.TryAddChild(_second);
        _window.SetContent(panel);
        _desktop.Windows.Add(_window);
        Frame();
        Frame();
    }

    [Fact]
    public void AFocusGivenByCode_ShowsAtOnce_BeforeAnyKey()
    {
        FocusFirst();

        Assert.Equal(UIInputMode.Pointer, _desktop.ActiveInputMode);
        AssertOnlyMarked(_first);
    }

    [Fact]
    public void AFocusMovedByTheKeyboard_StaysShown_WhenTheMouseMoves()
    {
        FocusFirst();
        Frame(Keys.Down);
        Frame();
        AssertOnlyMarked(_second);

        MoveMouse(new Point(690, 490));

        Assert.Equal(UIInputMode.Pointer, _desktop.ActiveInputMode);
        AssertOnlyMarked(_second);
    }

    [Fact]
    public void AFocusMovedByTheGamepad_StaysShown_WhenTheMouseMoves()
    {
        FocusFirst();
        PressDownOnTheGamepad();
        AssertOnlyMarked(_second);

        MoveMouse(new Point(690, 490));

        AssertOnlyMarked(_second);
    }

    [Fact]
    public void AFocusGivenByAClick_IsNotShown_UntilAKeyIsPressed_ThenStays()
    {
        Click(_second);
        Assert.Same(_second, _desktop.FocusedKeyboardHandler);
        AssertOnlyMarked(null);

        Frame(Keys.A);
        AssertOnlyMarked(_second);

        MoveMouse(new Point(690, 490));
        AssertOnlyMarked(_second);
    }

    [Theory]
    [InlineData(Keys.LeftShift)]
    [InlineData(Keys.RightControl)]
    [InlineData(Keys.LeftAlt)]
    [InlineData(Keys.LeftWindows)]
    [InlineData(Keys.CapsLock)]
    [InlineData(Keys.F5)]
    [InlineData(Keys.LeftControl, Keys.S)]
    [InlineData(Keys.LeftAlt, Keys.Enter)]
    [InlineData(Keys.LeftControl, Keys.LeftShift, Keys.S)]
    public void AModifierOrAShortcut_DoesNotShowTheFocusOfAClick(params Keys[] keys)
    {
        Click(_second);

        //  The modifier goes down first, and up last.
        for (var i = 1; i <= keys.Length; i++)
        {
            Frame(keys[..i]);
            AssertOnlyMarked(null);
        }

        for (var i = keys.Length - 1; i >= 0; i--)
        {
            Frame(keys[..i]);
            AssertOnlyMarked(null);
        }

        Frame();
        AssertOnlyMarked(null);
        Assert.Same(_second, _desktop.FocusedKeyboardHandler);

        //  The next key that is for the element shows it.
        Frame(Keys.A);
        AssertOnlyMarked(_second);
    }

    [Theory]
    [InlineData(Keys.LeftShift)]
    [InlineData(Keys.LeftControl)]
    [InlineData(Keys.RightAlt)]
    [InlineData(Keys.LeftWindows)]
    [InlineData(Keys.NumLock)]
    [InlineData(Keys.Pause)]
    [InlineData(Keys.Apps)]
    [InlineData(Keys.VolumeUp)]
    [InlineData(Keys.VolumeMute)]
    [InlineData(Keys.MediaPlayPause)]
    [InlineData(Keys.F5)]
    [InlineData(Keys.LeftControl, Keys.S)]
    [InlineData(Keys.LeftAlt, Keys.F4)]
    [InlineData(Keys.LeftControl, Keys.LeftShift, Keys.S)]
    public void AModifierOrAShortcut_GivesNoFocus_WhenNothingHasIt(params Keys[] keys)
    {
        for (var i = 1; i <= keys.Length; i++)
        {
            Frame(keys[..i]);
            Assert.Null(_desktop.FocusedKeyboardHandler);
        }

        for (var i = keys.Length - 1; i >= 0; i--)
        {
            Frame(keys[..i]);
            Assert.Null(_desktop.FocusedKeyboardHandler);
        }

        Frame();
        Assert.Null(_desktop.FocusedKeyboardHandler);

        //  The next key that is for the interface gives it.
        Frame(Keys.Enter);
        AssertOnlyMarked(_first);
    }

    [Fact]
    public void AKeyThatGoesUp_GivesNoFocus_WhenNothingHasIt()
    {
        //  The mouse moves on the frame the key goes down.
        _mouse = new Point(690, 490);
        Frame(Keys.W);
        Frame(Keys.W);
        Assert.Null(_desktop.FocusedKeyboardHandler);

        Frame();
        Frame();

        Assert.Null(_desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData(Keys.Tab)]
    [InlineData(Keys.LeftShift, Keys.Tab)]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Escape)]
    [InlineData(Keys.A)]
    public void AKeyForTheInterface_GivesTheFocusToTheFirstElement_WhenNothingHasIt(params Keys[] keys)
    {
        Frame(keys);
        Frame();

        AssertOnlyMarked(_first);
    }

    /// <summary>The press that gives the focus does not move it: the player had not seen where it was. The next one does.</summary>
    [Theory]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Tab)]
    public void TheSecondPressOfADirection_MovesTheFocus(Keys key)
    {
        Frame(key);
        AssertOnlyMarked(_first);
        Frame();

        Frame(key);

        AssertOnlyMarked(_second);
    }

    [Fact]
    public void ADirectionAfterAnotherKey_MovesTheFocusThatKeyGave()
    {
        Frame(Keys.A);
        AssertOnlyMarked(_first);

        Frame(Keys.A, Keys.Down);

        AssertOnlyMarked(_second);
    }

    [Fact]
    public void TheGamepad_GivesTheFocusToTheFirstElement_WhenNothingHasIt_ThenMovesIt()
    {
        PressDownOnTheGamepad();
        AssertOnlyMarked(_first);

        PressDownOnTheGamepad();
        AssertOnlyMarked(_second);
    }

    /// <summary>An application that maps its own keys sends the action after the update that reads the key.</summary>
    [Theory]
    [InlineData(Keys.J)]
    [InlineData(Keys.F8)]
    public void AMappedDirection_GivesTheFocusToTheFirstElement_WhenNothingHasIt_ThenMovesIt(Keys key)
    {
        _desktop.UseRawNavigationInput = false;

        PressMapped(key, InputAction.NavigateDown);
        AssertOnlyMarked(_first);

        PressMapped(key, InputAction.NavigateDown);
        AssertOnlyMarked(_second);
    }

    /// <summary>With no button marked, a confirm only marks the first one, and the next press runs it: decision of the author, 2026-12-31.</summary>
    [Theory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    public void TheFirstConfirm_OnlyMarksTheFirstButton_AndTheSecondRunsIt(Keys key)
    {
        var clicks = CountClicks(_first);

        Frame(key);
        AssertOnlyMarked(_first);
        Frame(key);
        Frame();
        Assert.Equal(0, clicks());

        Frame(key);
        Frame();
        Assert.Equal(1, clicks());
        AssertOnlyMarked(_first);
    }

    [Fact]
    public void TheFirstConfirmOfTheGamepad_OnlyMarksTheFirstButton_AndTheSecondRunsIt()
    {
        var clicks = CountClicks(_first);

        PressOnTheGamepad(HoldingA);
        AssertOnlyMarked(_first);
        Assert.Equal(0, clicks());

        PressOnTheGamepad(HoldingA);
        Assert.Equal(1, clicks());
    }

    [Theory]
    [InlineData(Keys.J)]
    [InlineData(Keys.F8)]
    public void AMappedConfirm_OnlyMarksTheFirstButton_AndTheSecondRunsIt(Keys key)
    {
        _desktop.UseRawNavigationInput = false;
        var clicks = CountClicks(_first);

        PressMapped(key, InputAction.Submit);
        AssertOnlyMarked(_first);
        Assert.Equal(0, clicks());

        PressMapped(key, InputAction.Submit);
        Assert.Equal(1, clicks());
    }

    /// <summary>Same rule for the button under the mouse, which holds back the automatic focus: the first press marks it, and not the first of the window.</summary>
    [Theory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    public void AConfirmUnderAHoveredButton_OnlyMarksIt_AndTheNextPressRunsIt(Keys key)
    {
        var clicks = CountClicks(_second);
        MoveMouse(CenterOf(_second));

        for (var i = 0; i < HeldFrames; i++)
        {
            Frame(key);
        }

        AssertOnlyMarked(_second);
        Assert.True(_desktop.IsFocusShown);
        Frame();
        Assert.Equal(0, clicks());

        Frame(key);
        Frame();
        Assert.Equal(1, clicks());
        AssertOnlyMarked(_second);
    }

    [Fact]
    public void AConfirmOfTheGamepadUnderAHoveredButton_OnlyMarksIt_EvenHeld_AndTheNextPressRunsIt()
    {
        var clicks = CountClicks(_second);
        MoveMouse(CenterOf(_second));

        HoldOnTheGamepad(HoldingA);
        AssertOnlyMarked(_second);
        Assert.Equal(0, clicks());

        PressOnTheGamepad(NoButton);
        PressOnTheGamepad(HoldingA);
        Assert.Equal(1, clicks());
    }

    [Theory]
    [InlineData(Keys.J)]
    [InlineData(Keys.F8)]
    public void AMappedConfirmUnderAHoveredButton_OnlyMarksIt_AndTheNextPressRunsIt(Keys key)
    {
        _desktop.UseRawNavigationInput = false;
        var clicks = CountClicks(_second);
        MoveMouse(CenterOf(_second));

        PressMapped(key, InputAction.Submit);
        RepeatMapped(key, InputAction.Submit);
        AssertOnlyMarked(_second);
        Assert.Equal(0, clicks());

        PressMapped(key, InputAction.Submit);
        Assert.Equal(1, clicks());
    }

    /// <summary>A menu keeps the keys, over the button or elsewhere. The mouse has not moved since it opened.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void AConfirmWithAMenuOpen_GoesToTheMenu_NotToTheButtonUnderTheMouse(bool isOverTheButton, bool isGamepad)
    {
        var clicks = CountClicks(_second);
        MoveMouse(CenterOf(_second));
        var menu = OpenMenu(isOverTheButton ? CenterOf(_second) - new Point(5, 5) : new Point(300, 300));
        Assert.Null(_desktop.FocusedKeyboardHandler);

        PressConfirm(isGamepad);
        AssertOnlyMarked(null);
        Assert.Same(menu.Items[0], _desktop.FocusedKeyboardHandler);

        PressConfirm(isGamepad);
        Assert.Equal(0, clicks());
        AssertOnlyMarked(null);
    }

    [Theory]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    [InlineData(Keys.Tab)]
    public void ADirectionWithAMenuOpen_GoesToTheMenu_NotToTheButtonUnderTheMouse(Keys key)
    {
        MoveMouse(CenterOf(_second));
        var menu = OpenMenu(new Point(300, 300));

        Frame(key);
        Frame();

        AssertOnlyMarked(null);
        Assert.Same(menu.Items[0], _desktop.FocusedKeyboardHandler);
    }

    public enum Cover
    {
        OpenList,
        ModalWindow,
        NestedWindow,
        OtherWindow,
    }

    /// <summary>The mouse has not moved since something opened over the button: the player no longer sees it.</summary>
    [Theory]
    [InlineData(Cover.OpenList, true)]
    [InlineData(Cover.OpenList, false)]
    [InlineData(Cover.ModalWindow, true)]
    [InlineData(Cover.ModalWindow, false)]
    [InlineData(Cover.NestedWindow, true)]
    [InlineData(Cover.NestedWindow, false)]
    [InlineData(Cover.OtherWindow, true)]
    [InlineData(Cover.OtherWindow, false)]
    public void AConfirmOverACoveredButton_NeitherMarksNorRunsIt(Cover cover, bool isGamepad)
    {
        MGComboBox<string> list = new(_window) { PreferredHeight = 20 };
        list.SetItemsSource(new List<string> { "One", "Two", "Three", "Four" });
        ((MGStackPanel)_window.Content).TryInsertChild(0, list);
        Frame();
        Frame();
        var clicks = CountClicks(_first);
        MoveMouse(CenterOf(_first));
        Assert.Same(_first, _window.HoveredElement);

        switch (cover)
        {
            case Cover.OpenList:
                list.IsDropdownOpen = true;
                break;
            case Cover.ModalWindow:
                _window.PushModalWindow(new MGWindow(_window, 0, 0, 200, 200));
                break;
            case Cover.NestedWindow:
                _window.AddNestedWindow(new MGWindow(_window, 0, 0, 200, 200));
                break;
            case Cover.OtherWindow:
                _desktop.Windows.Add(new MGWindow(_desktop, 0, 0, 200, 200));
                break;
        }

        //  What opened has its bounds. The window below only forgets its hovered element on the next update.
        Frame();
        Frame();
        Assert.Same(_first, _window.HoveredElement);

        PressConfirm(isGamepad);
        AssertOnlyMarked(null);
        Assert.NotSame(_first, _desktop.FocusedKeyboardHandler);

        PressConfirm(isGamepad);
        PressConfirm(isGamepad);
        Assert.Equal(0, clicks());
    }

    public enum Choice
    {
        Mouse,
        Keyboard,
        Gamepad,
    }

    /// <summary>Nothing had the focus when the menu opened, so there is nothing to give it back to. The row of the closed menu does not keep it.</summary>
    [Theory]
    [InlineData(Choice.Mouse, false)]
    [InlineData(Choice.Mouse, true)]
    [InlineData(Choice.Keyboard, false)]
    [InlineData(Choice.Keyboard, true)]
    [InlineData(Choice.Gamepad, false)]
    [InlineData(Choice.Gamepad, true)]
    public void AConfirmAfterAMenuClosed_DoesNotRunItsRowAgain(Choice choice, bool isInASubmenu)
    {
        var runs = 0;
        MGContextMenu menu = new(_window, "");
        var row = AddRow(menu, isInASubmenu, () => runs++);
        OpenMenu(menu, new Point(300, 300));
        Assert.Null(_desktop.FocusedKeyboardHandler);

        Choose(choice, menu, row, isInASubmenu);
        Assert.Equal(1, runs);
        Assert.Null(_desktop.ActiveContextMenu);

        //  As when a window closes: the keyboard and the gamepad leave the focus to the window below, the mouse leaves none.
        if (choice == Choice.Mouse)
        {
            Assert.Null(_desktop.FocusedKeyboardHandler);
            PressConfirm(isGamepad: false);
        }

        AssertOnlyMarked(_first);
        PressConfirm(choice == Choice.Gamepad);
        PressConfirm(choice == Choice.Gamepad);
        Assert.Equal(1, runs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AConfirmAfterEscapeClosedAMenu_DoesNotRunItsRow(bool isOverAButton)
    {
        if (isOverAButton)
        {
            MoveMouse(CenterOf(_second));
        }

        var runs = 0;
        MGContextMenu menu = new(_window, "");
        menu.AddButton("Item", _ => runs++);
        OpenMenu(menu, new Point(300, 300));
        PressConfirm(isGamepad: false);
        Assert.Same(menu.Items[0], _desktop.FocusedKeyboardHandler);

        Frame(Keys.Escape);
        Frame();
        Assert.Null(_desktop.ActiveContextMenu);
        if (isOverAButton)
        {
            //  The hover holds back the automatic focus.
            Assert.Null(_desktop.FocusedKeyboardHandler);
            PressConfirm(isGamepad: false);
        }

        AssertOnlyMarked(isOverAButton ? _second : _first);
        PressConfirm(isGamepad: false);
        Assert.Equal(0, runs);
    }

    [Theory]
    [InlineData(Choice.Mouse, false)]
    [InlineData(Choice.Mouse, true)]
    [InlineData(Choice.Keyboard, false)]
    [InlineData(Choice.Keyboard, true)]
    [InlineData(Choice.Gamepad, false)]
    [InlineData(Choice.Gamepad, true)]
    public void AMenuThatCloses_GivesTheFocusBackToTheButtonThatHadIt(Choice choice, bool isInASubmenu)
    {
        FocusFirst();
        var clicks = CountClicks(_first);
        var runs = 0;
        MGContextMenu menu = new(_window, "");
        var row = AddRow(menu, isInASubmenu, () => runs++);
        OpenMenu(menu, new Point(300, 300));

        Choose(choice, menu, row, isInASubmenu);
        Assert.Equal(1, runs);
        AssertOnlyMarked(_first);

        PressConfirm(choice == Choice.Gamepad);
        Assert.Equal(1, runs);
        Assert.Equal(1, clicks());
    }

    /// <summary>The button that chose the row stays down: neither the row nor the button under the menu answers its repeats.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldConfirmThatChoosesARow_RunsItOnce(bool hadFocus)
    {
        if (hadFocus)
        {
            FocusFirst();
        }

        var clicks = CountClicks(_first);
        var runs = 0;
        MGContextMenu menu = new(_window, "");
        menu.AddButton("Item", _ => runs++);
        OpenMenu(menu, new Point(300, 300));
        PressDownOnTheGamepad();
        Assert.Same(menu.Items[0], _desktop.FocusedKeyboardHandler);

        HoldOnTheGamepad(HoldingA);

        Assert.Equal(1, runs);
        Assert.Equal(0, clicks());
        AssertOnlyMarked(_first);
    }

    [Fact]
    public void AConfirm_RunsTheButtonThatHasTheFocus_NotTheOneUnderTheMouse()
    {
        FocusFirst();
        var clicks = CountClicks(_first);
        var hoveredClicks = CountClicks(_second);
        MoveMouse(CenterOf(_second));

        Frame(Keys.Enter);
        Frame();

        Assert.Equal(1, clicks());
        Assert.Equal(0, hoveredClicks());
        AssertOnlyMarked(_first);
    }

    /// <summary>The press that gives the focus does nothing more while it is held: a gamepad button repeats after 350 ms.</summary>
    [Fact]
    public void AConfirmHeldOnTheGamepad_ThatGaveTheFocus_DoesNotRunTheButton_UntilItIsPressedAgain()
    {
        var clicks = CountClicks(_first);

        HoldOnTheGamepad(HoldingA);
        AssertOnlyMarked(_first);
        Assert.Equal(0, clicks());

        PressOnTheGamepad(NoButton);
        PressOnTheGamepad(HoldingA);
        Assert.Equal(1, clicks());
    }

    [Fact]
    public void ADirectionHeldOnTheGamepad_ThatGaveTheFocus_DoesNotMoveIt_UntilItIsPressedAgain()
    {
        HoldOnTheGamepad(HoldingDown);
        AssertOnlyMarked(_first);

        PressOnTheGamepad(NoButton);
        PressOnTheGamepad(HoldingDown);
        AssertOnlyMarked(_second);
    }

    /// <summary>Another button is another press, even while the one that gave the focus is still down.</summary>
    [Fact]
    public void AnotherButton_ActsWhileTheOneThatGaveTheFocusIsHeld()
    {
        var clicks = CountClicks(_first);
        HoldOnTheGamepad(HoldingDown);

        HoldOnTheGamepad(new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, Buttons.DPadDown | Buttons.A), 1);

        Assert.Equal(1, clicks());
        AssertOnlyMarked(_first);
    }

    [Fact]
    public void AConfirmHeldOnTheGamepad_OnAButtonAlreadyMarked_KeepsRepeating()
    {
        FocusFirst();
        var clicks = CountClicks(_first);

        HoldOnTheGamepad(HoldingA);

        Assert.True(clicks() > 1);
    }

    [Theory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Tab)]
    public void AKeyHeld_ThatGaveTheFocus_DoesNothingMore(Keys key)
    {
        var clicks = CountClicks(_first);

        for (var i = 0; i < HeldFrames; i++)
        {
            Frame(key);
        }

        AssertOnlyMarked(_first);
        Assert.Equal(0, clicks());
    }

    /// <summary>An application that maps its own keys sends their repeats itself.</summary>
    [Theory]
    [InlineData(Keys.J, InputAction.NavigateDown)]
    [InlineData(Keys.F8, InputAction.NavigateDown)]
    [InlineData(Keys.J, InputAction.Submit)]
    [InlineData(Keys.F8, InputAction.Submit)]
    public void TheRepeatsOfAMappedPress_ThatGaveTheFocus_DoNothing_UntilItIsPressedAgain(Keys key, InputAction action)
    {
        _desktop.UseRawNavigationInput = false;
        var clicks = CountClicks(_first);

        PressMapped(key, action);
        RepeatMapped(key, action);
        RepeatMapped(key, action);
        AssertOnlyMarked(_first);
        Assert.Equal(0, clicks());

        PressMapped(key, action);
        if (action == InputAction.Submit)
        {
            Assert.Equal(1, clicks());
        }
        else
        {
            AssertOnlyMarked(_second);
        }
    }

    [Fact]
    public void TheRepeatOfAMappedDirection_MovesAFocusItDidNotGive()
    {
        _desktop.UseRawNavigationInput = false;
        FocusFirst();

        RepeatMapped(Keys.J, InputAction.NavigateDown);

        AssertOnlyMarked(_second);
    }

    /// <summary>A default choice has the focus from the start: one press is enough, even when the player only used the mouse before.</summary>
    [Fact]
    public void AConfirm_RunsAButtonThatCodeGaveTheFocus_AtTheFirstPress()
    {
        FocusFirst();
        var clicks = CountClicks(_first);

        Frame(Keys.Enter);
        Frame();

        Assert.Equal(1, clicks());
    }

    /// <summary>Same rule for an element that uses the arrows itself: its value stays.</summary>
    [Fact]
    public void TheDirectionThatGivesTheFocusToASlider_DoesNotChangeItsValue()
    {
        MGSlider slider = new(_window, 0, 10, 5) { PreferredHeight = 20 };
        _window.SetContent(slider);
        Frame();
        Frame();

        Frame(Keys.Right);
        Frame();
        Assert.Same(slider, _desktop.FocusedKeyboardHandler);
        Assert.Equal(5f, slider.Value);

        Frame(Keys.Right);
        Assert.True(slider.Value > 5f);
    }

    /// <summary>A shortcut that closes the window that has the focus does not leave the keyboard without a target.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWindowClosedByAShortcut_GivesTheFocusToTheOneBelow_OnlyWhenItHadIt(bool hasFocus)
    {
        var dialog = new MGWindow(_desktop, 300, 0, 200, 200);
        MGButton close = new(dialog);
        dialog.SetContent(close);
        _desktop.Windows.Add(dialog);
        Frame();
        Frame();
        if (hasFocus)
        {
            Click(close);
            Assert.Same(close, _desktop.FocusedKeyboardHandler);
        }

        Frame(Keys.LeftControl);
        Frame(Keys.LeftControl, Keys.W);
        Assert.True(dialog.TryCloseWindow());
        Frame(Keys.LeftControl);
        Frame();

        Assert.Same(hasFocus ? _first : null, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AKeyHeldDuringAClick_ThenReleased_DoesNotShowTheFocusOfTheClick()
    {
        Frame(Keys.W);
        _mouse = CenterOf(_second);
        Frame(Keys.W);
        Frame(ButtonState.Pressed, Keys.W);
        Frame(Keys.W);
        Frame(Keys.W);
        Assert.Same(_second, _desktop.FocusedKeyboardHandler);
        AssertOnlyMarked(null);

        Frame();
        Frame();

        AssertOnlyMarked(null);
    }

    [Fact]
    public void AMenuClosedByTheKeyboard_GivesTheMarkBack_EvenWhenTheMouseMovesAtThatMoment()
    {
        FocusFirst();
        Frame(Keys.A);
        var menu = OpenMenu();
        Frame(Keys.Down);
        Frame();
        Assert.Same(menu.Items[0], _desktop.FocusedKeyboardHandler);

        Frame(Keys.Escape);
        Assert.Null(_desktop.ActiveContextMenu);
        MoveMouse(new Point(690, 490));

        AssertOnlyMarked(_first);

        //  Shown, but still given back as a pointer does: nothing scrolls to it.
        Assert.Equal(KeyboardFocusSource.Pointer, _desktop.LastFocusChangeSource);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMenuClosedByAClick_GivesTheMarkBack_OnlyToAnElementThatHadIt(bool isShown)
    {
        if (isShown)
        {
            FocusFirst();
        }
        else
        {
            Click(_first);
        }

        var menu = OpenMenu();
        Click(menu.Items[0]);
        Assert.Null(_desktop.ActiveContextMenu);

        Assert.Same(_first, _desktop.FocusedKeyboardHandler);
        AssertOnlyMarked(isShown ? _first : null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AListClosedByAClick_LeavesTheMarkAsItWas(bool isShown)
    {
        MGComboBox<string> list = new(_window) { PreferredHeight = 40 };
        list.SetItemsSource(new List<string> { "One", "Two" });
        ((MGStackPanel)_window.Content).TryAddChild(list);
        Frame();
        Frame();
        if (isShown)
        {
            list.Focus(KeyboardFocusSource.Keyboard);
            Frame();
            Frame(Keys.Enter);
            Frame();
        }
        else
        {
            Click(list);
        }

        Assert.True(list.IsDropdownOpen);
        Frame();
        Click(list.Dropdown.TraverseVisualTree().OfType<MGButton>().Last(x => x.LayoutBounds.Height > 0));

        Assert.False(list.IsDropdownOpen);
        Assert.Equal("Two", list.SelectedItem);
        Assert.Same(list, _desktop.FocusedKeyboardHandler);
        Assert.Equal(isShown, list.VisualState.IsFocused);
    }

    [Fact]
    public void TheMark_FollowsTheLastDevice_FromTheMouseToTheKeyboardToTheGamepadAndBack()
    {
        Click(_second);
        AssertOnlyMarked(null);

        Frame(Keys.Up);
        Frame();
        AssertOnlyMarked(_first);

        PressDownOnTheGamepad();
        AssertOnlyMarked(_second);

        Click(_first);
        Assert.Same(_first, _desktop.FocusedKeyboardHandler);
        AssertOnlyMarked(null);
    }

    [Fact]
    public void AFocusThatComesBack_IsShownAgain()
    {
        FocusFirst();
        MGWindow other = new(_desktop, 300, 0, 200, 200);
        MGButton otherButton = new(other);
        other.SetContent(otherButton);
        _desktop.Windows.Add(other);
        Frame();
        Frame();
        otherButton.Focus();
        Frame();
        Frame();
        AssertOnlyMarked(otherButton);

        _desktop.Windows.Remove(other);
        _first.Focus();
        Frame();
        Frame();

        AssertOnlyMarked(_first);
    }

    [Fact]
    public void TheMouseOverAnotherButton_MarksItAsHovered_AndLeavesTheFocusMarkWhereItIs()
    {
        FocusFirst();

        MoveMouse(CenterOf(_second));

        AssertOnlyMarked(_first);
        Assert.Equal(SecondaryVisualState.Hovered, _second.VisualState.Secondary);
        Assert.Equal(SecondaryVisualState.None, _first.VisualState.Secondary);
    }

    [Fact]
    public void TheMouseOverTheFocusedButton_ShowsBoth()
    {
        FocusFirst();

        MoveMouse(CenterOf(_first));

        AssertOnlyMarked(_first);
        Assert.Equal(SecondaryVisualState.Hovered, _first.VisualState.Secondary);
    }

    [Theory]
    [MemberData(nameof(ButtonsOfEveryTheme))]
    public void EveryTheme_RingsTheFocusedButton_WithAColorThatStandsOut(MGTheme.BuiltInTheme theme, MGElementType type)
    {
        var background = new MGTheme(theme, "Arial").GetBackgroundBrush(type);

        var focused = Assert.IsType<MGBorderedFillBrush>(background.FocusedValue);
        Assert.True(focused.BorderThickness.Left >= 2 && focused.BorderThickness.Top >= 2);
        var ring = Assert.IsType<MGSolidFillBrush>(Assert.IsType<MGUniformBorderBrush>(focused.BorderBrush).Brush).Color;
        var normal = Assert.IsType<MGSolidFillBrush>(background.NormalValue).Color;
        var hovered = Color.Lerp(normal, new Color(background.FocusedColor!.Value, 255), background.FocusedColor.Value.A / 255f);

        //  3:1, what WCAG 2.2 (1.4.11) asks of the visual state of a control. The hover never gets there: the two are told apart.
        Assert.True(Contrast(ring, normal) >= 3, $"ring {Contrast(ring, normal):0.00}");
        Assert.True(Contrast(ring, Assert.IsType<MGSolidFillBrush>(focused.FillBrush).Color) >= 3);
        Assert.True(Contrast(hovered, normal) < 3, $"hover {Contrast(hovered, normal):0.00}");
    }

    public static TheoryData<MGTheme.BuiltInTheme, MGElementType> ButtonsOfEveryTheme()
    {
        TheoryData<MGTheme.BuiltInTheme, MGElementType> data = new();
        foreach (var theme in new[] { MGTheme.BuiltInTheme.Dark_Blue, MGTheme.BuiltInTheme.Light_Gray, MGTheme.BuiltInTheme.Dark })
        {
            data.Add(theme, MGElementType.Button);
            data.Add(theme, MGElementType.ToggleButton);
            data.Add(theme, MGElementType.ComboBox);
        }

        data.Add(MGTheme.BuiltInTheme.Dark_Blue, MGElementType.ProgressButton);
        return data;
    }

    private static double Contrast(Color a, Color b)
    {
        double first = Luminance(a), second = Luminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            double value = channel / 255d;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    private void FocusFirst()
    {
        _first.Focus();
        Frame();
        Frame();
        Assert.Same(_first, _desktop.FocusedKeyboardHandler);
    }

    private void AssertOnlyMarked(MGElement marked)
    {
        if (marked != null)
        {
            Assert.Same(marked, _desktop.FocusedKeyboardHandler);
            Assert.Equal(PrimaryVisualState.Focused, marked.VisualState.Primary);
        }

        foreach (var button in new[] { _first, _second })
        {
            if (button != marked)
            {
                Assert.Equal(PrimaryVisualState.Normal, button.VisualState.Primary);
            }
        }
    }

    private void PressConfirm(bool isGamepad)
    {
        if (isGamepad)
        {
            PressOnTheGamepad(HoldingA);
        }
        else
        {
            Frame(Keys.Enter);
            Frame();
        }
    }

    private MGContextMenu OpenMenu() => OpenMenu(new Point(300, 300));

    private MGContextMenu OpenMenu(Point position)
    {
        MGContextMenu menu = new(_window, "");
        menu.AddButton("Item", _ => { });
        OpenMenu(menu, position);
        return menu;
    }

    private void OpenMenu(MGContextMenu menu, Point position)
    {
        Assert.True(_desktop.TryOpenContextMenu(menu, position));
        Frame();
        Frame();
        Assert.Same(menu, _desktop.ActiveContextMenu);
    }

    private static MGContextMenuItem AddRow(MGContextMenu menu, bool isInASubmenu, Action run)
    {
        if (!isInASubmenu)
        {
            return menu.AddButton("Item", _ => run());
        }

        var parent = menu.AddButton("More", _ => { });
        parent.Submenu = new MGContextMenu(menu);
        return parent.Submenu.AddButton("Item", _ => run());
    }

    private void Choose(Choice choice, MGContextMenu menu, MGContextMenuItem row, bool isInASubmenu)
    {
        if (choice == Choice.Mouse)
        {
            if (isInASubmenu)
            {
                MoveMouse(CenterOf(menu.Items[0]));
                Assert.NotNull(menu.ActiveContextMenu);
            }

            Click(row);
            return;
        }

        var isGamepad = choice == Choice.Gamepad;
        PressDirection(isGamepad, Keys.Down, HoldingDown);
        Assert.Same(menu.Items[0], _desktop.FocusedKeyboardHandler);
        if (isInASubmenu)
        {
            PressDirection(isGamepad, Keys.Right, HoldingRight);
            Assert.NotNull(menu.ActiveContextMenu);
            PressDirection(isGamepad, Keys.Down, HoldingDown);
            Assert.Same(row, _desktop.FocusedKeyboardHandler);
        }

        PressConfirm(isGamepad);
    }

    private void PressDirection(bool isGamepad, Keys key, GamePadState button)
    {
        if (isGamepad)
        {
            PressOnTheGamepad(button);
        }
        else
        {
            Frame(key);
            Frame();
        }
    }

    private static Point CenterOf(MGElement element) => element.LayoutBounds.Center;

    private static Func<int> CountClicks(MGButton button)
    {
        var clicks = 0;
        button.AddCommandHandler((_, _) => clicks++);
        return () => clicks;
    }

    private void PressMapped(Keys key, InputAction action) => SendMapped(key, action, isRepeat: false);

    private void RepeatMapped(Keys key, InputAction action) => SendMapped(key, action, isRepeat: true);

    private void SendMapped(Keys key, InputAction action, bool isRepeat)
    {
        Frame(key);
        InputActionContext context = new(InputActionSource.Keyboard, isRepeat ? InputActionPhase.Repeated : InputActionPhase.Pressed,
            TimeSpan.FromMilliseconds(_elapsedMs), isRepeat, key);
        _desktop.TryHandleInputAction(new InputActionEvent(action, context));
        Frame();
    }

    private void PressDownOnTheGamepad() => PressOnTheGamepad(HoldingDown);

    private void HoldOnTheGamepad(GamePadState held, int frames = HeldFrames)
    {
        _desktop.InputTracker.GamePad.StateOverride = held;
        for (var i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    private void PressOnTheGamepad(GamePadState held)
    {
        _desktop.InputTracker.GamePad.StateOverride = held;
        Frame();
        _desktop.InputTracker.GamePad.StateOverride = NoButton;
        Frame();
    }

    private void MoveMouse(Point position)
    {
        _mouse = position;
        Frame();
        Frame();
    }

    private void Click(MGElement element)
    {
        MoveMouse(CenterOf(element));
        Frame(ButtonState.Pressed);
        Frame();
        MoveMouse(Nowhere);
        Frame();
    }

    private void Frame(params Keys[] keysDown) => Frame(ButtonState.Released, keysDown);

    private void Frame(ButtonState left, params Keys[] keysDown)
    {
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(_elapsedMs),
            TimeSpan.FromMilliseconds(16),
            new MouseState(_mouse.X, _mouse.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            new KeyboardState(keysDown)));
        _desktop.Update();
        _elapsedMs += 16;
    }
}
