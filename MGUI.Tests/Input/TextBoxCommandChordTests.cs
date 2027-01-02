using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Input;

/// <summary>
/// A letter typed with Control or Alt is a command and writes nothing in a text box (ADR-0070). AltGr, which Windows reports
/// as Control with the right Alt, keeps writing.
/// </summary>
public class TextBoxCommandChordTests
{
    [Theory]
    [InlineData(Keys.LeftControl, Keys.S)]
    [InlineData(Keys.RightControl, Keys.F)]
    [InlineData(Keys.LeftAlt, Keys.S)]
    public void ALetterWithControlOrAlt_WritesNothing(Keys modifier, Keys letter)
    {
        Harness h = Harness.Focused();

        h.KeyFrame(modifier);
        h.KeyFrame(modifier, letter);
        h.KeyFrame();

        Assert.Equal("", h.TextBox.Text);
    }

    [Theory]
    [InlineData(Keys.LeftControl, Keys.RightAlt, Keys.E, '€')]
    [InlineData(Keys.LeftControl, Keys.LeftAlt, Keys.E, '€')]
    [InlineData(Keys.LeftControl, Keys.RightAlt, Keys.D0, '@')]
    public void AltGr_StillWrites(Keys control, Keys alt, Keys key, char character)
    {
        Harness h = Harness.Focused();

        h.KeyFrame(control, alt);
        h.Runtime.Input.Keyboard.QueueTextInput(character, key);
        h.KeyFrame(control, alt, key);
        h.KeyFrame();

        Assert.Equal(character.ToString(), h.TextBox.Text);
    }

    // Control with these letters is a shortcut (cut, copy, paste, undo, redo, select all, duplicate): AltGr is not.
    [Theory]
    [InlineData(Keys.X, 'ź')]
    [InlineData(Keys.C, 'ć')]
    [InlineData(Keys.V, '@')]
    [InlineData(Keys.Z, 'ż')]
    [InlineData(Keys.Y, '¥')]
    [InlineData(Keys.A, 'ą')]
    [InlineData(Keys.D, 'đ')]
    public void AltGrWithAShortcutLetter_WritesItsCharacter(Keys key, char character)
    {
        Harness h = Harness.Focused();

        h.KeyFrame(Keys.LeftControl, Keys.RightAlt);
        h.Runtime.Input.Keyboard.QueueTextInput(character, key);
        h.KeyFrame(Keys.LeftControl, Keys.RightAlt, key);
        h.KeyFrame();

        Assert.Equal(character.ToString(), h.TextBox.Text);
    }

    [Theory]
    [InlineData("b", "n", "nx")]
    [InlineData("b", "b", "bx")]
    public void TypingOverASelection_LeavesTheCaretAfterTheTypedText(string first, string second, string expected)
    {
        Harness h = Harness.Focused();
        h.Type(first[0]);
        h.KeyFrame(Keys.LeftControl);
        h.KeyFrame(Keys.LeftControl, Keys.A);
        h.KeyFrame();

        h.Type(second[0]);
        Assert.Equal(0, h.TextBox.CurrentSelection?.Length ?? 0);
        h.Type('x');

        Assert.Equal(expected, h.TextBox.Text);
    }

    [Fact]
    public void ControlAlone_KeepsTheShortcut()
    {
        Harness h = Harness.Focused();
        h.Runtime.Input.Keyboard.QueueTextInput('b', Keys.B);
        h.KeyFrame(Keys.B);
        h.KeyFrame();

        h.KeyFrame(Keys.LeftControl);
        h.KeyFrame(Keys.LeftControl, Keys.A);
        h.KeyFrame();
        h.Runtime.Input.Keyboard.QueueTextInput('n', Keys.N);
        h.KeyFrame(Keys.N);
        h.KeyFrame();

        Assert.Equal("n", h.TextBox.Text);
    }

    // A host that reports AltGr as the right Alt alone must not lose what is typed.
    [Fact]
    public void ALetterWithTheRightAltAlone_IsWritten()
    {
        Harness h = Harness.Focused();

        h.KeyFrame(Keys.RightAlt);
        h.Runtime.Input.Keyboard.QueueTextInput('ą', Keys.A);
        h.KeyFrame(Keys.RightAlt, Keys.A);
        h.KeyFrame();

        Assert.Equal("ą", h.TextBox.Text);
    }

    [Fact]
    public void ADigitWithControl_IsNotALetterChord_AndIsWritten()
    {
        Harness h = Harness.Focused();

        h.KeyFrame(Keys.LeftControl);
        h.KeyFrame(Keys.LeftControl, Keys.NumPad1);
        h.KeyFrame();

        Assert.Equal("1", h.TextBox.Text);
    }

    // The letter is still held when Control goes up: its repeat must not write it.
    [Fact]
    public void ALetterHeldAfterControlIsReleased_IsNotRepeated()
    {
        Harness h = Harness.Focused();

        h.KeyFrame(Keys.LeftControl);
        h.KeyFrame(Keys.LeftControl, Keys.S);
        for (int frame = 0; frame < 100; frame++)
        {
            h.KeyFrame(Keys.S);
        }

        Assert.Equal("", h.TextBox.Text);
    }

    [Fact]
    public void ClearKeyboardFocus_LeavesTheTextBox_AndSaysSoAtOnce()
    {
        Harness h = Harness.Focused();
        MGElement left = null;
        h.Desktop.FocusedKeyboardHandlerChanged += (_, e) => left = e.PreviousValue;

        h.Desktop.ClearKeyboardFocus();

        Assert.Same(h.TextBox, left);
        Assert.Null(h.Desktop.FocusedKeyboardHandler);
        h.KeyFrame();
        Assert.Null(h.Desktop.FocusedKeyboardHandler);
    }

    private sealed class Harness
    {
        public GraphTestRuntime Runtime { get; }
        public MGDesktop Desktop { get; }
        public MGTextBox TextBox { get; }
        private int _frame;

        private Harness(GraphTestRuntime runtime, MGDesktop desktop, MGTextBox textBox)
        {
            Runtime = runtime;
            Desktop = desktop;
            TextBox = textBox;
        }

        public static Harness Focused()
        {
            GraphTestRuntime runtime = new(new Rectangle(0, 0, 800, 600));
            MGDesktop desktop = new(runtime);
            MGWindow window = new(desktop, 0, 0, 400, 200) { WindowStyle = WindowStyle.None };
            MGTextBox textBox = new(window);
            window.SetContent(textBox);
            desktop.Windows.Add(window);

            Harness h = new(runtime, desktop, textBox);
            h.KeyFrame();
            h.KeyFrame();
            Rectangle bounds = textBox.LayoutBounds;
            h.Frame(MouseAt(bounds.Center.X, bounds.Center.Y, ButtonState.Pressed), new KeyboardState());
            h.Frame(MouseAt(bounds.Center.X, bounds.Center.Y, ButtonState.Released), new KeyboardState());
            h.Frame(MouseAt(bounds.Center.X, bounds.Center.Y, ButtonState.Released), new KeyboardState());
            Assert.Same(textBox, desktop.FocusedKeyboardHandler);
            return h;
        }

        public void Type(char character)
        {
            Keys key = (Keys)char.ToUpperInvariant(character);
            Runtime.Input.Keyboard.QueueTextInput(character, key);
            KeyFrame(key);
            KeyFrame();
        }

        public void KeyFrame(params Keys[] pressedKeys)
            => Frame(MouseAt(0, 0, ButtonState.Released), new KeyboardState(pressedKeys));

        private void Frame(MouseState mouse, KeyboardState keyboard)
        {
            _frame++;
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16), mouse, keyboard));
            Desktop.Update();
        }

        private static MouseState MouseAt(int x, int y, ButtonState left)
            => new(x, y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
    }
}
