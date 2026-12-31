using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input.GamePad;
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
    private static readonly Point Nowhere = new(700, 500);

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
    [InlineData(Keys.A)]
    public void AKeyForTheInterface_GivesTheFocus_WhenNothingHasIt(params Keys[] keys)
    {
        Frame(keys);
        Frame();

        Assert.NotNull(_desktop.FocusedKeyboardHandler);
        AssertOnlyMarked(_desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void TheGamepad_GivesTheFocus_WhenNothingHasIt()
    {
        PressDownOnTheGamepad();

        Assert.NotNull(_desktop.FocusedKeyboardHandler);
        AssertOnlyMarked(_desktop.FocusedKeyboardHandler);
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

    private MGContextMenu OpenMenu()
    {
        MGContextMenu menu = new(_window, "");
        menu.AddButton("Item", _ => { });
        Assert.True(_desktop.TryOpenContextMenu(menu, new Point(300, 300)));
        Frame();
        Frame();
        Assert.Same(menu, _desktop.ActiveContextMenu);
        return menu;
    }

    private static Point CenterOf(MGElement element) => element.LayoutBounds.Center;

    private void PressDownOnTheGamepad()
    {
        _desktop.InputTracker.GamePad.StateOverride = HoldingDown;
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
