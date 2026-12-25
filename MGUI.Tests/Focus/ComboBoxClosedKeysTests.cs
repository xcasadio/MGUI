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

        Assert.True(harness.Combo.TryHandleNavigationAction(action));
        Assert.Equal(-1, harness.Combo.SelectedIndex);
    }
}
