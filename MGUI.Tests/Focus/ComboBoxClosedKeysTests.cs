using System;
using System.Reflection;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Focus;

/// <summary>Tab leaves a combo box without changing its value (ADR-0054); a value that is not in the list is never replaced
/// by a key.</summary>
public class ComboBoxClosedKeysTests
{
    private sealed class Harness
    {
        private int _time;

        public GraphTestRuntime Runtime { get; }
        public MGDesktop Desktop { get; }
        public MGButton Previous { get; }
        public MGComboBox<string> Combo { get; }
        public MGButton Next { get; }

        public Harness()
        {
            Runtime = new(new Rectangle(0, 0, 800, 600));
            Desktop = new(Runtime);
            MGWindow window = new(Desktop, 0, 0, 400, 300) { WindowStyle = WindowStyle.None };
            Previous = new(window) { PreferredHeight = 24 };
            Combo = new(window) { PreferredWidth = 160, PreferredHeight = 24 };
            Combo.SetItemsSource(new[] { "Ground", "Water", "Door" });
            Combo.SelectedIndex = 0;
            Next = new(window) { PreferredHeight = 24 };
            MGStackPanel panel = new(window, Orientation.Vertical);
            panel.TryAddChild(Previous);
            panel.TryAddChild(Combo);
            panel.TryAddChild(Next);
            window.SetContent(panel);
            Desktop.Windows.Add(window);
            Desktop.Update();
            Desktop.Update();
            Focus(Combo);
        }

        private void Focus(MGElement element)
            => typeof(MGDesktop).GetProperty(nameof(MGDesktop.FocusedKeyboardHandler), BindingFlags.Public | BindingFlags.Instance)!
                .GetSetMethod(true)!.Invoke(Desktop, new object[] { element });

        public void Press(params Keys[] keys)
        {
            Frame(keys);
            Frame();
        }

        private void Frame(params Keys[] keys)
        {
            _time += 16;
            Runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(_time),
                TimeSpan.FromMilliseconds(16),
                new MouseState(0, 0, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState(keys)));
            Desktop.Update();
        }
    }

    [Fact]
    public void Tab_OnAClosedComboBox_MovesToTheNextElement_AndKeepsTheValue()
    {
        Harness harness = new();

        harness.Press(Keys.Tab);

        Assert.Equal("Ground", harness.Combo.SelectedItem);
        Assert.Same(harness.Next, harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ShiftTab_OnAClosedComboBox_MovesToThePreviousElement_AndKeepsTheValue()
    {
        Harness harness = new();
        harness.Combo.SelectedIndex = 1;

        harness.Press(Keys.LeftShift, Keys.Tab);

        Assert.Equal("Water", harness.Combo.SelectedItem);
        Assert.Same(harness.Previous, harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Tab_OnAnOpenComboBox_ClosesTheListWithoutCommitting_AndMovesOn()
    {
        Harness harness = new();
        harness.Combo.IsDropdownOpen = true;
        harness.Press();
        harness.Press(Keys.Down);
        Assert.NotNull(harness.Combo.HoveredItem);

        harness.Press(Keys.Tab);

        Assert.False(harness.Combo.IsDropdownOpen);
        Assert.Equal("Ground", harness.Combo.SelectedItem);
        Assert.Same(harness.Next, harness.Desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData(Keys.Up)]
    [InlineData(Keys.Down)]
    public void AnArrow_OnAValueThatIsNotInTheList_ChangesNothing_AndMovesToTheNeighbour(Keys key)
    {
        Harness harness = new();
        harness.Combo.SelectedIndex = -1;

        harness.Press(key);

        Assert.Equal(-1, harness.Combo.SelectedIndex);
        Assert.Same(key == Keys.Up ? harness.Previous : harness.Next, harness.Desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData(Keys.Home)]
    [InlineData(Keys.End)]
    [InlineData(Keys.PageUp)]
    [InlineData(Keys.PageDown)]
    [InlineData(Keys.W)]
    public void AKey_OnAValueThatIsNotInTheList_ChangesNothing(Keys key)
    {
        Harness harness = new();
        harness.Combo.SelectedIndex = -1;

        harness.Press(key);

        Assert.Equal(-1, harness.Combo.SelectedIndex);
        Assert.Same(harness.Combo, harness.Desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData(Keys.Down, "Water")]
    [InlineData(Keys.End, "Door")]
    public void AKey_OnAValueInTheList_StillChangesIt(Keys key, string expected)
    {
        Harness harness = new();

        harness.Press(key);

        Assert.Equal(expected, harness.Combo.SelectedItem);
    }

    [Theory]
    [InlineData(UINavigationAction.MoveUp)]
    [InlineData(UINavigationAction.MoveDown)]
    public void TheDirectionalPad_OnAValueThatIsNotInTheList_ChangesNothing(UINavigationAction action)
    {
        Harness harness = new();
        harness.Combo.SelectedIndex = -1;

        Assert.False(harness.Combo.TryHandleNavigationAction(action));
        Assert.Equal(-1, harness.Combo.SelectedIndex);
    }

    private static readonly GamePadState NoButton = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Array.Empty<Buttons>());

    [Fact]
    public void TheGamepad_CrossesAVerticalMenuOfCombosWithoutAValue_DownThenUp()
    {
        GamepadMenu menu = new(selectedIndex: -1);

        foreach (MGElement expected in new MGElement[] { menu.First, menu.Second, menu.After })
        {
            menu.Press(Buttons.DPadDown);
            Assert.Same(expected, menu.Desktop.FocusedKeyboardHandler);
        }

        foreach (MGElement expected in new MGElement[] { menu.Second, menu.First, menu.Before })
        {
            menu.Press(Buttons.DPadUp);
            Assert.Same(expected, menu.Desktop.FocusedKeyboardHandler);
        }

        Assert.Equal(-1, menu.First.SelectedIndex);
        Assert.Equal(-1, menu.Second.SelectedIndex);
    }

    [Fact]
    public void TheGamepad_OnAComboWithAValue_ChangesItAndStays()
    {
        GamepadMenu menu = new(selectedIndex: 0);
        menu.Press(Buttons.DPadDown);

        menu.Press(Buttons.DPadDown);

        Assert.Equal("Water", menu.First.SelectedItem);
        Assert.Same(menu.First, menu.Desktop.FocusedKeyboardHandler);
    }

    /// <summary>Button, two combo boxes, button, driven by the states of a gamepad.</summary>
    private sealed class GamepadMenu
    {
        private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 800, 600));
        private int _time;

        public MGDesktop Desktop { get; }
        public MGButton Before { get; }
        public MGComboBox<string> First { get; }
        public MGComboBox<string> Second { get; }
        public MGButton After { get; }

        public GamepadMenu(int selectedIndex)
        {
            Desktop = new(_runtime);
            MGWindow window = new(Desktop, 0, 0, 400, 300) { WindowStyle = WindowStyle.None };
            Before = new(window) { PreferredWidth = 160, PreferredHeight = 24 };
            First = CreateCombo(window, selectedIndex);
            Second = CreateCombo(window, selectedIndex);
            After = new(window) { PreferredWidth = 160, PreferredHeight = 24 };
            MGStackPanel panel = new(window, Orientation.Vertical);
            foreach (MGElement element in new MGElement[] { Before, First, Second, After })
            {
                panel.TryAddChild(element);
            }

            window.SetContent(panel);
            Desktop.Windows.Add(window);
            Frame(NoButton);
            Frame(NoButton);
            Before.Focus(KeyboardFocusSource.Programmatic);
            Frame(NoButton);
            Assert.Same(Before, Desktop.FocusedKeyboardHandler);
        }

        private static MGComboBox<string> CreateCombo(MGWindow window, int selectedIndex)
        {
            MGComboBox<string> combo = new(window) { PreferredWidth = 160, PreferredHeight = 24 };
            combo.SetItemsSource(new[] { "Ground", "Water", "Door" });
            combo.SelectedIndex = selectedIndex;
            return combo;
        }

        public void Press(Buttons button)
        {
            Frame(new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, button));
            Frame(NoButton);
        }

        private void Frame(GamePadState gamePad)
        {
            _time += 16;
            Desktop.InputTracker.GamePad.StateOverride = gamePad;
            _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_time), TimeSpan.FromMilliseconds(16), default, default));
            Desktop.Update();
        }
    }
}
